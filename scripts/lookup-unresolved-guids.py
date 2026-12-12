#!/usr/bin/env python3
"""Resolve the GUIDs that tfplan2md could not name and add them to a principal mapping file.

Usage:
    scripts/lookup-unresolved-guids.py <unresolved.json> <principals.json>

<unresolved.json> is the file written by `tfplan2md --unresolved-guids <file>`. The script looks the IDs up
in Microsoft Graph with your signed-in Azure CLI session (`az login`; the account needs permission to read
directory objects):

1. `POST https://graph.microsoft.com/v1.0/directoryObjects/getByIds` in batches of up to 1,000 IDs adds
   users, groups, service principals and applications to their mapping sections.
2. Each remaining ID is tried as an application (client) ID with
   `GET https://graph.microsoft.com/v1.0/applications(appId='<id>')`; hits go to `applications`.

Existing entries are never overwritten; the mapping file is created when it does not exist. A flat-format
mapping file ({ "id": "name" }) is refused, because tfplan2md ignores flat entries once a file has sections.
IDs that could not be found are printed. tfplan2md itself never calls a network service; this script is the only part that
does, and only when you run it.

The `az` executable is taken from the TFPLAN2MD_AZ environment variable, or from PATH.

Related feature: docs/features/147-guid-display-name-resolution/specification.md (decision U3).
"""

import json
import os
import re
import shutil
import subprocess
import sys

GRAPH = "https://graph.microsoft.com/v1.0"
BATCH_SIZE = 1000
GUID = re.compile(r"[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}")
SECTIONS = {
    "#microsoft.graph.user": "users",
    "#microsoft.graph.group": "groups",
    "#microsoft.graph.servicePrincipal": "servicePrincipals",
    "#microsoft.graph.application": "applications",
}


def find_az():
    """Returns the az executable, or exits with a message."""
    az = os.environ.get("TFPLAN2MD_AZ") or shutil.which("az")
    if not az:
        sys.exit("Error: the Azure CLI (az) was not found. Install it and run 'az login', or set TFPLAN2MD_AZ.")
    return az


def az_rest(az, method, url, body=None):
    """Calls `az rest` and returns the parsed JSON response, or None when the call fails."""
    command = [az, "rest", "--method", method, "--url", url]
    if body is not None:
        command += ["--headers", "Content-Type=application/json", "--body", json.dumps(body)]
    result = subprocess.run(command, capture_output=True, text=True, check=False)
    if result.returncode != 0:
        return None
    return json.loads(result.stdout) if result.stdout.strip() else {}


def read_ids(path):
    """Reads the unique, lower-case GUIDs of an unresolved GUIDs file; other values never reach a Graph URL."""
    with open(path, encoding="utf-8") as handle:
        document = json.load(handle)
    ids = []
    skipped = 0
    for entry in document.get("unresolved", []):
        value = str(entry.get("id", "")).strip().lower()
        if not GUID.fullmatch(value):
            skipped += 1
        elif value not in ids:
            ids.append(value)
    if skipped:
        print(f"Skipped {skipped} value{'s that are not GUIDs' if skipped > 1 else ' that is not a GUID'}.")
    return ids


def read_mapping(path):
    """Reads the mapping file, or returns an empty mapping when it does not exist. Exits for a flat-format file."""
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as handle:
        mapping = json.load(handle)
    if any(isinstance(value, str) and GUID.fullmatch(key.lower()) for key, value in mapping.items()):
        sys.exit(f"Error: {path} uses the flat format. Move its entries into sections such as \"users\" and "
                 "\"groups\" first; tfplan2md ignores flat entries once the file has sections.")
    return mapping


def lookup(az, ids):
    """Returns ({id: (section, displayName)}, [not found ids])."""
    found = {}
    for start in range(0, len(ids), BATCH_SIZE):
        batch = ids[start:start + BATCH_SIZE]
        response = az_rest(az, "POST", f"{GRAPH}/directoryObjects/getByIds",
                           {"ids": batch, "types": ["user", "group", "servicePrincipal", "application"]})
        if response is None:
            sys.exit("Error: the Microsoft Graph lookup failed. Check 'az login' and your directory read permission.")
        for item in response.get("value", []):
            section = SECTIONS.get(item.get("@odata.type", ""))
            object_id = str(item.get("id", "")).lower()
            name = item.get("displayName")
            if section and object_id and name:
                found[object_id] = (section, name)

    for value in [candidate for candidate in ids if candidate not in found]:
        application = az_rest(az, "GET", f"{GRAPH}/applications(appId='{value}')")
        if application and application.get("displayName"):
            found[value] = ("applications", application["displayName"])

    return found, [candidate for candidate in ids if candidate not in found]


def has_entry(section, object_id):
    """Checks whether a mapping section (object map or array) already holds an ID."""
    if isinstance(section, dict):
        return any(key.lower() == object_id for key in section)
    if isinstance(section, list):
        return any(str(item.get("id", "")).lower() == object_id for item in section if isinstance(item, dict))
    return False


def merge(mapping, found):
    """Adds found objects to the mapping without overwriting; returns the number added."""
    added = 0
    for object_id, (name, display_name) in found.items():
        section = mapping.setdefault(name, {})
        if has_entry(section, object_id):
            continue
        if isinstance(section, list):
            section.append({"id": object_id, "displayName": display_name})
        else:
            section[object_id] = display_name
        added += 1
    return added


def main(argv):
    if len(argv) != 3 or argv[1] in ("-h", "--help"):
        print(__doc__.strip())
        return 0 if len(argv) == 2 else 2

    unresolved_path, mapping_path = argv[1], argv[2]
    ids = read_ids(unresolved_path)
    if not ids:
        print("No unresolved GUIDs.")
        return 0

    mapping = read_mapping(mapping_path)
    found, missing = lookup(find_az(), ids)
    added = merge(mapping, found)
    with open(mapping_path, "w", encoding="utf-8") as handle:
        json.dump(mapping, handle, indent=2, ensure_ascii=False)
        handle.write("\n")

    print(f"Added {added} of {len(ids)} IDs to {mapping_path}.")
    if missing:
        print("Not found:")
        for value in missing:
            print(f"  {value}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
