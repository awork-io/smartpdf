# COS-001: COS Object Model & Deterministic PDF Writer

- **Status:** verified
- **Milestone:** M0
- **Dependencies:** none
- **Normative References:** ISO 32000-1 §7.3, §7.5; ISO 32000-2 §7.3, §7.5

## Summary

Defines the pure managed COS object model (`SmartPdf.Core.Cos`) and deterministic PDF 1.7 / 2.0 serializer supporting indirect objects, Flate streams, cross-reference tables, placeholder patching, and incremental updates.

## Requirements

- **COS-001/R1** *(unit)*: `Cos` shall represent all core PDF object types (`CosNull`, `CosBoolean`, `CosInteger`, `CosReal`, `CosName`, `CosString` as raw bytes, `CosArray`, `CosDictionary`, `CosStream`, `CosIndirectReference`) independently from serialization.
- **COS-001/R2** *(unit, validator:qpdf)*: `CosWriter` shall emit a valid PDF 1.7 (`%PDF-1.7`) or PDF 2.0 (`%PDF-2.0`) header with the 4-byte binary comment marker (`%>127` bytes), indirect objects, accurate cross-reference offsets, and `%%EOF`.
- **COS-001/R3** *(unit, validator:qpdf)*: `CosWriter` shall escape PDF names (`#XX` for delimiters/non-ASCII/whitespace) and strings accurately so all byte sequences round-trip cleanly.
- **COS-001/R4** *(unit, validator:qpdf)*: `CosWriter` shall support `/FlateDecode` stream compression via BCL `ZLibStream` and emit exact `/Length` entries.
- **COS-001/R5** *(unit)*: Serialization shall be 100% deterministic — writing the same object graph twice shall yield byte-identical output with zero wall-clock or random dependencies.
- **COS-001/R6** *(unit)*: `CosWriter` shall expose a placeholder-reservation/patching mechanism and a per-object transform hook to support future PAdES signatures and AES-256 encryption without breaking the API.

## Non-Goals

- Reading existing PDFs (see [COS-003](COS-003-cos-reader.md)).
- Object streams (`/ObjStm`), cross-reference streams, and linearization.
