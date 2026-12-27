# HTML report (2.0.0-beta.1)

First pre-release of tfplan2md 2.0. It adds a self-contained, interactive HTML report next to the markdown report, for
attaching to pull requests and pipeline runs. Markdown output is the same as in 1.x, except for the additions for Terraform
1.16 and 1.17 below.

This is a beta: it is not tagged `latest` on Docker Hub and not published to Homebrew. Please report problems in
[GitHub issues](https://github.com/oocx/tfplan2md/issues).

## ✨ Features

- **HTML report:** `--format html` writes one HTML file, and `--html-output <file>` writes it in addition to markdown
  from the same run. The file has no external references and makes no network requests.
- **Everything the markdown report shows:** summary, module grouping, attribute diffs, large values, outputs, drift,
  static analysis findings, resolved names, and the special views for Azure Firewall, NSG rules, role assignments,
  AzApi, Azure AD, Microsoft Graph and Azure DevOps resources.
- **Made for large plans:** a verdict at the top, a module and resource navigator, filters by action, module, provider,
  type and findings with a live count, search, and keyboard navigation.
- **Details on demand:** popovers for full resource IDs, findings, large values and well-known ports; an inline or
  side-by-side layout for the diffs of large values.
- **Works without JavaScript:** scripts only add search, copy buttons and keyboard navigation. It has a
  light and a dark theme.
- **Sensitive values stay out:** they never appear anywhere in the HTML file. Each side of a change is hidden only when
  Terraform marks that side, so a public value next to a secret one stays visible, as in markdown since 1.54.3.
  `--show-sensitive` is rejected when it is combined with HTML output.
- **Secrets in JSON text (new since 2.0.0-beta.1, both formats):** when a plan makes an attribute with JSON text (`jsonencode`)
  sensitive, the old text no longer shows the secrets in it that did not change. The rest of the old text stays visible.

- **Ten new views (new since 2.0.0-beta.1, HTML only):** all are on by default during the beta.
  - A **change map** ends the summary of plans with 50 resources or more: one square per resource, by module and risk.
    `--no-html-change-map` switches it off.
  - **Same change, many resources** shows a change that five or more resources of one type have in common only once, and
    lists the resources that also change something else. A new filter hides the equal cards. `--no-html-same-changes`
    switches it off.
  - **Replacement causes** draws which edit leads to which replacements and changes, also across modules. Where the plan
    does not prove a cause, it says so. `--no-html-replacement-causes` switches it off.
  - **Resource previews:** a name or ID of another resource in the plan opens a card with its change, findings, role
    assignments and members. `--no-html-resource-previews` switches them off.
  - **Network map** draws the address space and the subnets of a virtual network to scale, before and after, and warns
    about overlaps, also with peered networks in the plan. `--no-html-network-map` switches it off.
  - **Traffic matrix** shows what a network security group allows and blocks, before and after, with the rule that
    decides. It warns about management ports that open to the Internet and about rules that never take effect.
    `--no-html-traffic-matrix` switches it off.
  - **Access tree** shows who gets access to what through Azure role assignments, including inherited access. It warns
    about roles that move to a wider scope and about roles that can give access to others. `--no-html-access-tree`
    switches it off.
  - **Conditional Access flow** shows a policy as who, to what, when and then, for `azuread` and `msgraph`. It warns about
    new exclusions, removed grant controls and policies that are switched off or to report-only.
    `--no-html-conditional-access-flow` switches it off.
  - **Lifecycle timeline** shows how long a storage management policy keeps data in each tier, and warns if data is
    deleted earlier or if a rule deletes more data than before. `--no-html-lifecycle-timeline` switches it off.
  - **Value explanations** for IPv4 ranges, durations, Container Apps job schedules, storage replication types and App
    Service plan sizes, with a comparison when the value changes. `--no-html-value-explanations` switches them off.

The report targets current Chromium-based browsers (Chrome, Edge). Other browsers show the content, but some interactive
parts may not work.

- **Terraform 1.16 and 1.17 (new since 2.0.0-beta.1):** both formats show more of what a plan contains.
  - A replacement that keeps the old object (`destroy = false`) is its own kind of change, "⏏️ Replace, keep old". Before, it
    looked like an ordinary replacement, although the old object stays in place without Terraform.
  - Failed checks have their own section after the summary, with their messages: `check` blocks, preconditions,
    postconditions, and conditions of variables and outputs.
  - Replaced and destroyed resources say why, for example "Replacement forced by `location`" or "Destroyed because the
    resource is no longer in the configuration".
  - Actions say what happens when they fail, and which resource an invoked action was called for.

- **Names for networks and IP addresses (new since 2.0.0-beta.1):** both formats show the name next to an address, for example
  `10.20.4.0/24 (snet-app)` or `10.10.5.31 (in snet-build)`. An address that nobody named now stands out.
  - Virtual networks, subnets and other Azure resources of the plan give names without any setup.
  - `--network-mapping <file>` adds names and descriptions for everything outside the plan. `scripts/create-network-mapping.cs` creates the
    file from Azure and keeps the texts that you add.
  - Names, descriptions and resource IDs become part of the report. Think of that before you publish a report in a public pull request.

## 🐛 Bug fixes

- **Child resources under the right parent (new since 2.0.0-beta.1, both formats):** if a plan had two virtual networks with the same name in
  different resource groups, the subnets of both were shown under the first one. The same happened to routes, network security
  rules and DNS records. The resource group, the resource ID, the reference in the configuration and the module now decide. If they
  don't, the child keeps a section of its own.

## 🚨 Breaking changes

- `--large-value-format` is no longer supported. 1.x versions already stop with an error when it is used. Use `--render-target`
  (`github`, `azuredevops` or `bitbucket`) instead.

- Networks and IP addresses in the markdown report have a name behind them if the plan or the mapping file has one. A tool that reads
  addresses from the markdown gets a different text. `--no-network-names` gives the old one.

- The print layout of the HTML report in 2.0.0-beta.1 is gone. The report is made for a screen that is at least 1052 pixels wide,
  GitHub's default view of a PR Artifact.

## ▶️ Getting started

```bash
# Markdown for the comment and HTML for the details, from one run
docker run --rm --user "$(id -u):$(id -g)" -v "$(pwd):/data" oocx/tfplan2md:2.0.0-beta.1 \
  /data/plan.json --output /data/plan.md --html-output /data/plan.html

# Attach the HTML report to a GitHub pull request (PR Artifacts, public preview)
gh extension install github/gh-pr-artifact
gh pr-artifact publish 123 plan.html
```

For Azure DevOps, publish `plan.html` as a pipeline artifact. The
[documentation](https://github.com/oocx/tfplan2md/blob/v2.0.0-beta.1/docs/features.md#html-report-20-pre-release)
has an example and describes all options.
