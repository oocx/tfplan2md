# HTML report (2.0.0-beta.2)

Second pre-release of tfplan2md 2.0. 2.0 adds a self-contained, interactive HTML report next to the markdown report, for attaching
to pull requests and pipeline runs. This beta adds ten new views to it, names for networks and IP addresses, and support for
Terraform 1.16 and 1.17.

This is a beta: it is not tagged `latest` on Docker Hub and not published to Homebrew. Please report problems in
[GitHub issues](https://github.com/oocx/tfplan2md/issues). The
[2.0 beta page](https://oocx.github.io/tfplan2md/2-0.html) has example reports.

## ✨ New since 2.0.0-beta.1

- **Ten new views (HTML only):** all are on by default during the beta. `--no-html-<name>` switches one off.
  - A **change map** ends the summary of plans with 50 resources or more: one square per resource, by module and risk
    (`change-map`).
  - **Same change, many resources** shows a change that five or more resources of one type have in common only once, and
    lists the resources that also change something else. A new filter hides the equal cards (`same-changes`).
  - **Replacement causes** draws which edit leads to which replacements and changes, also across modules. Where the plan
    does not prove a cause, it says so (`replacement-causes`).
  - **Resource previews:** a name or ID of another resource in the plan opens a card with its change, findings, role
    assignments and members (`resource-previews`).
  - **Network map** draws the address space and the subnets of a virtual network to scale, before and after, and warns
    about overlaps, also with peered networks in the plan (`network-map`).
  - **Traffic matrix** shows what a network security group allows and blocks, before and after, with the rule that
    decides. It warns about management ports that open to the Internet and about rules that never take effect
    (`traffic-matrix`).
  - **Access tree** shows who gets access to what through Azure role assignments, including inherited access. It warns
    about roles that move to a wider scope and about roles that can give access to others (`access-tree`).
  - **Conditional Access flow** shows a policy as who, to what, when and then, for `azuread` and `msgraph`. It warns about
    new exclusions, removed grant controls and policies that are switched off or to report-only (`conditional-access-flow`).
  - **Lifecycle timeline** shows how long a storage management policy keeps data in each tier, and warns if data is
    deleted earlier or if a rule deletes more data than before (`lifecycle-timeline`).
  - **Value explanations** for IPv4 ranges, durations, Container Apps job schedules, storage replication types and App
    Service plan sizes, with a comparison when the value changes (`value-explanations`).
- **Names for networks and IP addresses (both formats):** the name stands next to the address, for example
  `10.20.4.0/24 (snet-app)` or `10.10.5.31 (in snet-build)`. An address that nobody named now stands out.
  - Virtual networks, subnets and other Azure resources of the plan give names without any setup.
  - `--network-mapping <file>` adds names and descriptions for everything outside the plan. The script
    `scripts/create-network-mapping.cs` creates the file from Azure and keeps the texts that you add.
  - Names, descriptions and resource IDs become part of the report. Think of that before you publish a report in a public pull request.
- **Terraform 1.16 and 1.17 (both formats):**
  - A replacement that keeps the old object (`destroy = false`) is its own kind of change, "⏏️ Replace, keep old". Before, it
    looked like an ordinary replacement, although the old object stays in place without Terraform.
  - Failed checks have their own section after the summary, with their messages: `check` blocks, preconditions,
    postconditions, and conditions of variables and outputs.
  - Replaced and destroyed resources say why, for example "Replacement forced by `location`" or "Destroyed because the
    resource is no longer in the configuration".
  - Actions say what happens when they fail, and which resource an invoked action was called for.
- **New navigator (HTML only):** the names lead, each module shows the mix of its changes, and resources with findings have a mark
  with the number and the highest severity. Selecting an entry also opens its card.

## 📄 The HTML report in 2.0

- **One file:** `--format html` writes one HTML file, and `--html-output <file>` writes it in addition to markdown
  from the same run. The file has no external references and makes no network requests.
- **Everything the markdown report shows:** summary, module grouping, attribute diffs, large values, outputs, drift,
  static analysis findings, resolved names, and the special views for Azure Firewall, NSG rules, role assignments,
  AzApi, Azure AD, Microsoft Graph and Azure DevOps resources.
- **Made for large plans:** a verdict at the top, a module and resource navigator, filters by action, module, provider,
  type and findings with a live count, search, and keyboard navigation.
- **Details on demand:** popovers for full resource IDs, findings, large values and well-known ports; an inline or
  side-by-side layout for the diffs of large values.
- **Works without JavaScript:** scripts only add search, copy buttons and keyboard navigation. It has a light and a dark theme.
- **Sensitive values stay out:** they never appear anywhere in the HTML file. Each side of a change is hidden only when
  Terraform marks that side, so a public value next to a secret one stays visible, as in markdown since 1.54.3.
  `--show-sensitive` is rejected when it is combined with HTML output.

The report targets current Chromium-based browsers (Chrome, Edge). Other browsers show the content, but some interactive
parts may not work.

## 🐛 Bug fixes since 2.0.0-beta.1

- **Secrets in JSON text (both formats):** when a plan makes an attribute with JSON text (`jsonencode`)
  sensitive, the old text no longer shows the secrets in it that did not change. The rest of the old text stays visible.
- **Child resources under the right parent (both formats):** if a plan had two virtual networks with the same name in
  different resource groups, the subnets of both were shown under the first one. The same happened to routes, network security
  rules and DNS records. The resource group, the resource ID, the reference in the configuration and the module now decide. If they
  don't, the child keeps a section of its own.
- **Findings (HTML only):** a resource with several findings shows the icon of the most severe one.

## 🚨 Breaking changes

Compared with 1.x:

- `--large-value-format` is no longer supported. 1.x versions already stop with an error when it is used. Use `--render-target`
  (`github`, `azuredevops` or `bitbucket`) instead.
- Networks and IP addresses in the markdown report have a name behind them if the plan or the mapping file has one. A tool that reads
  addresses from the markdown gets a different text. `--no-network-names` gives the old one.
- The markdown report shows the additions for Terraform 1.16 and 1.17 above, if the plan contains them.

Compared with 2.0.0-beta.1:

- The print layout of the HTML report is gone. The report is made for a screen that is at least 1052 pixels wide,
  GitHub's default view of a PR Artifact.

## ⚠️ Known limits

- `scripts/create-network-mapping.cs` was tested only with recorded answers, not yet with a real Azure subscription. It only reads from
  Azure. Please report what does not work.
- IPv6 ranges such as `fd00:20::/48` get no name in ordinary attribute tables.
- A secret inside YAML text or a connection string can still show in the old value if only the new state marks it as sensitive.

## ▶️ Getting started

```bash
# Markdown for the comment and HTML for the details, from one run
docker run --rm --user "$(id -u):$(id -g)" -v "$(pwd):/data" oocx/tfplan2md:2.0.0-beta.2 \
  /data/plan.json --output /data/plan.md --html-output /data/plan.html

# Attach the HTML report to a GitHub pull request (PR Artifacts, public preview)
gh extension install github/gh-pr-artifact
gh pr-artifact publish 123 plan.html
```

For Azure DevOps, publish `plan.html` as a pipeline artifact. The
[documentation](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.2/docs/features.md#html-report-20-pre-release)
has an example and describes all options.
