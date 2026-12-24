# LAY-004: Layers and Positioning

- **Status:** verified
- **Milestone:** M9
- **Dependencies:** LAY-001, LAY-002, LAY-003, API-001, API-002, CNF-001
- **Normative References:** ISO 32000-2 §8.3.4 (transformation matrices), §8.4.2 (graphics state stack), §14.6 (marked content), §14.8.2.2 (artifacts), ISO 14289-1 §7.1

## Summary

Sections gain full-page background and foreground layers. `Positioned` places a block at exact coordinates, turned if wanted. `Stack` draws layers behind and on top of a block.

## Requirements

- **LAY-004/R1** *(unit, validator:verapdf)*: A `Section` shall support `Background` and `Foreground` blocks. They shall be laid out on the physical page, with the origin at its top-left corner and without its margins, on every page of the section, painted behind and in front of all other page content, and marked as `/Artifact`. The output shall pass veraPDF `2b` and `ua1`.
- **LAY-004/R2** *(unit, validator:mutool)*: A `Positioned` block shall place its `Child` by `Anchor` (`TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, `Center`), `X`, `Y`, `Width` and `Height` in the page or `Stack` that holds it, without moving any other block. `Rotation` shall turn it clockwise around the centre of its box with a `cm` matrix inside `q`/`Q`.
- **LAY-004/R3** *(unit, validator:verapdf, validator:mutool)*: A `Stack` shall take its size and place in the flow from `Primary`, draw `Background` layers behind it and `Foreground` layers on top of it, and hold `Positioned` blocks of its layers in the bounds of `Primary`. Its content shall be tagged, and the output shall pass veraPDF `2b` and `ua1`.
- **LAY-004/R4** *(unit, validator:qpdf, validator:verapdf, validator:mutool)*: The new nodes and properties shall be part of the JSON form and schema. A multi-page letterhead that uses R1 to R3 shall render to the same bytes from C# and from JSON, pass veraPDF `2b` and `ua1` and `qpdf --check`, and render with `mutool draw` without warnings, with its layers at their exact places.

## Frame Rules

- A **frame** is the area that positions are measured in: the physical page for `Section.Background` and `Section.Foreground`, and the bounds of `Primary` (without its margin) for the layers of a `Stack`.
- A layer block is laid out from the top-left corner of its frame and is as wide as the frame. A `Box` without a height that is a layer itself fills the height of the frame.
- A `Positioned` block anywhere in a layer belongs to the nearest frame. It is taken out of the flow: it has no size and no gap in the container that holds it, and is not a column of a `Row`.
- In one layer, the positioned blocks are painted after the other content, in document order. A positioned block inside another one is painted after the outer one.
- A `Positioned` block without a frame (in the content, header or footer of a section, or in `Primary` of a `Stack` that is not in a frame) is reported (`SPDF-LAY-009`) and placed in the flow as if it were its child.

## Placement Rules

- `Anchor` names the point of the frame and the same point of the block that meet at `X` = `Y` = 0.
- `X` is the distance from the anchored edge into the frame: to the right for left anchors, to the left for right anchors. `Y` is the same from the top or bottom edge. For `Center`, `X` moves right and `Y` moves down. Negative values move the other way, also out of the frame.
- Without `Width`, the block is as wide as its content needs without wrapping, at most as wide as the frame. Content without a width of its own, such as a divider, takes the width of the frame.
- Without `Height`, the block is as high as its content. With `Height`, a `Box` child without a height of its own fills it. Other content keeps its size at the top of the block.
- `Rotation` is in degrees, clockwise, around the centre of the placed box. It turns everything inside the box. A link is clickable in the upright rectangle around its turned area. A form field cannot be turned; it is reported (`SPDF-LAY-009`) and left out.

## Stack Rules

- Painting and reading order are `Background` layers in list order, `Primary`, then `Foreground` layers in list order.
- A `Stack` is never split across pages. A `Stack` that is higher than a page is placed and reported (`SPDF-LAY-001`).
- A layer that does not fit its frame is reported (`SPDF-LAY-001`). Positioned blocks may stick out of their frame.
- Layers of a `Stack` in the content of a section are tagged like other content. Give decorative images `AltText.Decorative`. In a section layer, header or footer they are artifacts.
- `Id` is allowed on blocks in the layers of a `Stack` in the content; blocks in section layers cannot be link targets.

## Diagnostics

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-LAY-009` | Error | A `Positioned` block has no page or `Stack` to be placed in, or a form field is turned. |

`SPDF-LAY-003` also reports an `X`, `Y`, `Width`, `Height` or `Rotation` that cannot be used.

## Non-Goals

- Splitting a `Stack` across pages.
- Rotating blocks in the flow, skewing and scaling.
- Positioning relative to other frames, such as a table cell that is not a `Stack`.
