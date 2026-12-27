# Analyzer Releases

### New Rules
Rule ID | Category | Severity | Notes
--------|----------|----------|------
JEG001 | JsonEmbedding | Warning | JSON additional file missing required EmbedAsJson=true metadata
JEG002 | JsonEmbedding | Warning | JSON additional file could not be read
HSG001 | HtmlStylesheet | Error | CSS file is neither css/<layer>.css for a known layer nor in css/components/
HSG002 | HtmlStylesheet | Error | CSS file contains '</style', which would end the embedded style element
HSG003 | HtmlStylesheet | Error | CSS file could not be read
HSG004 | HtmlScript | Error | Script file contains '</script' or '<!--', which would end or confuse the embedded script element
HSG005 | HtmlScript | Error | Script file contains a block comment
HSG006 | HtmlScript | Error | Script file could not be read, or more than one file is marked EmbedAsJs
