# LAY-002: Tables, Lists, Links and Outlines

- **Status:** verified
- **Milestone:** M3
- **Dependencies:** API-001, CNF-001, LAY-001, TXT-002
- **Normative References:** ISO 32000-1 §12.3 (destinations, outlines), §12.5.6.5 (link annotations), §14.7–14.8 (tagged PDF), ISO 14289-1 §7.5, §7.6, §7.18, ISO 19005-2 §6.3

## Summary

`Table`, `List` and `Link` nodes are laid out, paginated and tagged. Headings become document outlines (bookmarks).

## Requirements

- **LAY-002/R1** *(unit, validator:verapdf)*: A `Table` shall have columns of fixed (`Pt`), content (`Auto`) or shared (`Fr`) width, rows of cells with `ColSpan` and `RowSpan`, cell padding, borders, backgrounds, alternating row shading and per-column, per-row and per-cell text styles including alignment. Rows are never split; `HeaderRows` repeat on every continued page. Tags shall be `Table` › `THead`/`TBody` › `TR` › `TH`/`TD`, `TH` with `/Scope` `Column` (header rows) or `Row` (`HeaderColumns`), and `/ColSpan`/`/RowSpan` on spanning cells. Repeated header rows are artifacts. The output shall pass veraPDF `ua1`.
- **LAY-002/R2** *(unit, validator:verapdf)*: A `List` shall be ordered or unordered, with markers, a hanging indent and nested lists. Tags shall be `L` (with `/ListNumbering`) › `LI` › `Lbl` + `LBody`. The output shall pass veraPDF `ua1`.
- **LAY-002/R3** *(unit, validator:verapdf, validator:qpdf)*: A `Link` shall paint its text and add one `/Link` annotation per line, with a `URI` action, `/F 4`, `/Contents` and `/StructParent`, referenced by `OBJR` from a `Link` structure element. Only `http`, `https`, `mailto` and `tel` targets are written. The output shall pass veraPDF `2b` and `ua1` and `qpdf --check`.
- **LAY-002/R4** *(unit, validator:qpdf, validator:verapdf)*: Every heading of the body shall become an outline item, nested by level, with an `/XYZ` destination at the heading's page and position. The output shall pass veraPDF `2b` and `ua1` and `qpdf --check`.
- **LAY-002/R5** *(unit, validator:qpdf, validator:verapdf, validator:pdftotext, validator:mupdf)*: The new nodes shall be part of the JSON form and schema. The two-page invoice in `tests/corpus/invoice.json` shall render to the same bytes as its C# form, pass `qpdf --check` and veraPDF `2b` and `ua1`, give its text exactly through `pdftotext` and render with `mutool draw` without warnings.

## Table Rules

- `Columns` empty: as many equal `Fr(1)` columns as the widest row needs.
- Sizing: fixed columns first. `Auto` columns get their widest unwrapped content, but leave every `Fr` column room for its longest word; if that is too much they shrink towards their longest word. `Fr` columns share the rest by weight. Without an `Fr` column the table can be narrower than its area.
- A cell that needs more than the columns left in its row, or a span below 1, or a `RowSpan` that leaves the header or the body, is reported (`SPDF-LAY-007`) and clipped to what fits. Missing cells are written as empty cells, so every table is rectangular.
- Rows joined by a `RowSpan` move to the next page together. A row taller than a page is placed and reported (`SPDF-LAY-001`).
- A table has at most 200 columns.
- A table starts on a page only if its header rows and the first body rows fit there.
- Text style order in a cell: theme, `TableStyle.Text`, `TableStyle.HeaderText` (header rows), column `Align`, row `Style`, cell `Style`, then the node's own style.
- Default cell padding is 4 pt above and below and 6 pt left and right. There are no lines and no backgrounds by default.

## List Rules

- Markers: `1.`, `2.`, … from `Start`; unordered lists alternate `•` and `–` by nesting depth.
- The content starts 6 pt after the widest marker, or `Indent` after the start of the markers if that is further. Numbers are aligned at their end.
- In `LayoutReport`, an item (`listItem`) and its marker (`listLabel`) both carry the path of the item.
- A list can be split between items and between the lines of an item.

## Link Rules

- Characters outside printable ASCII in the target are percent-encoded as UTF-8.
- `/Contents` is `Alt`, or the link text. A link without text shows its target.
- Links are blue (`#0B57D0`) unless `Theme.Link` or a run style sets a color.
- Links in page headers, page footers and repeated table header rows stay clickable. Their text is an artifact; one `Link` element per node holds the annotations of all pages.
- A link inside a link, or a target of another kind, is reported (`SPDF-LNK-001`) and painted as plain text.

## Outline Rules

- Headings in page headers and footers are not listed.
- A heading whose level skips levels is a child of the nearest heading above it with a lower level.
- All items are open.

## Diagnostics

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-LAY-007` | Error | A table cell or span does not fit its table. |
| `SPDF-LNK-001` | Error | A link target is not an `http`, `https`, `mailto` or `tel` URI, or a link is inside a link. |

## Non-Goals

- Splitting a row across pages, footer rows (`TFoot`), captions, vertical alignment in cells.
- Custom list markers, links inside the document (to headings or pages), underlines.
- Widows and orphans.
