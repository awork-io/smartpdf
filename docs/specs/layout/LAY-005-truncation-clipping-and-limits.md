# LAY-005: Truncation, Clipping and Limits

- **Status:** verified
- **Milestone:** M11
- **Dependencies:** LAY-001, LAY-002, LAY-004, API-001, TXT-001, TXT-002, CNF-001
- **Normative References:** ISO 32000-2 §8.4.2 (graphics state stack), §8.5.4 (clipping path operators), §9.10.3 (`ToUnicode`), §14.6 (marked content), ISO 14289-1 §7.1, UAX #29

## Summary

Paragraphs can be cut to a number of lines with an ellipsis, boxes can clip their content, and a host can cap and cancel a render. These are the primitives of timelines, Gantt charts and other dense print layouts.

## Requirements

- **LAY-005/R1** *(unit, validator:verapdf)*: A `Paragraph` with `MaxLines = n` that wraps to more than `n` lines shall keep `n` lines and end the last one with an ellipsis that fits the line width. A value below 1 shall be reported (`SPDF-LAY-011`). The output shall pass veraPDF `2b` and `ua1`.
- **LAY-005/R2** *(unit, validator:verapdf, validator:mutool)*: A `Box` with `Clip` shall paint its children only inside its border, following the rounded corners of `CornerRadius`. The output shall pass veraPDF `2b` and `ua1`.
- **LAY-005/R3** *(unit)*: `RenderOptions.MaxPages` shall cap the number of pages: a document that needs more, or a cap below 1, shall be reported (`SPDF-LAY-010`) without a PDF. A cancelled `RenderOptions.CancellationToken` shall end the render with `OperationCanceledException`.
- **LAY-005/R4** *(unit, validator:qpdf, validator:verapdf, validator:mutool)*: `maxLines` and `clip` shall be part of the JSON form and schema. A Gantt page that uses R1 and R2 shall render to the same bytes from C# and from JSON, pass veraPDF `2b` and `ua1` and `qpdf --check`, and render with `mutool draw` without warnings.

## Truncation Rules

- Lines are wrapped as without `MaxLines`. Only line `n` changes.
- Text of line `n` is removed from its end, by whole grapheme clusters, until it and the ellipsis fit. White space before the ellipsis is removed.
- The ellipsis is `…` (U+2026), or `...` if the font has no glyph for it. It takes the style and link of the last text that is kept.
- If not even the ellipsis fits, it is painted alone and reported as overflow (`SPDF-LAY-001`).
- `LayoutBox.Text` holds the painted text. The removed text is not in the PDF.
- `MaxLines` also applies to a table caption. It does not change the widths that `auto` table columns and positioned blocks ask for.

## Clipping Rules

- The clip is the box inside its border (the padding box of CSS). Its corner radius is `CornerRadius` less the border width.
- The background and border of the box itself are not clipped.
- Clipping hides content, it does not remove it: text extraction and screen readers still find it. Use `MaxLines` to leave text out.
- What a clip cuts off is not reported as overflow (`SPDF-LAY-001`) of the box.
- Boxes in clipped boxes clip to the area that all of them share.
- A link is clickable only in the visible rectangle of its box; a link with nothing visible has no annotation. The test uses the rectangle of the clip, not its corners.
- Form fields are annotations; they are not clipped.
- A clipped box that is split across pages clips each part.

## Limit Rules

- `MaxPages` is checked while pages are filled. Nothing is written for a document over the limit, and `RenderResult.Layout` is empty.
- The token is checked while blocks are measured, lines are wrapped, pages are filled and the file is written.

## Diagnostics

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-LAY-010` | Error | The document needs more pages than `RenderOptions.MaxPages` allows, or the limit is below 1. |
| `SPDF-LAY-011` | Error | `MaxLines` is below 1. The paragraph is painted in full. |

## Non-Goals

- Fading or ellipsis at the start or middle of a line.
- Keeping the removed text for screen readers or text extraction.
- Clipping rows, tables or layer stacks; put them in a `Box`.
- A time or memory limit inside the engine; use the cancellation token.
