# ADR-0003: Spec-Driven & Validator-Driven Conformance

- **Status:** Accepted
- **Date:** 2026-12-24

## Context

PDF specifications (ISO 32000, ISO 19005, ISO 14289) are large, subtle, and partially paywalled. Hand-written unit tests alone routinely miss compliance defects in xref streams, `ToUnicode` CMaps, XMP schemas, and PDF/UA structure trees.

## Decision

1. Every capability is defined in `docs/specs/<area>/` with numbered requirements (`AREA-NNN/Rn`) citing normative ISO clauses and open validator rules.
2. Tests reference requirement IDs via `[Spec("AREA-NNN/Rn")]` and are tracked in `docs/specs/STATUS.md`.
3. External open-source validators (`qpdf --check`, `veraPDF`, `pdftotext`, Arlington, Mustang, `mutool`, `hb-shape`) run in a pinned Docker image (`tools/validators/Dockerfile`) in CI — strictly test-only, never runtime dependencies.
4. Conformance rules require **negative preflight tests**: verify `veraPDF` fails when preflight is bypassed and SmartPdf reports the mapped diagnostic when preflight is enabled.

## Consequences

- Every milestone (M0–M6) is objectively verified against industry-standard oracles.
- AI coding agents have unambiguous, machine-verifiable acceptance criteria per requirement ID.
