# AGENTS.md — SmartPdf Contributor & Agent Guide

Read this file before changing code or specifications.

## Core Invariants

1. **Zero native runtime dependencies.** `src/SmartPdf.Core` must depend **only** on the .NET BCL. Never add SkiaSharp, HarfBuzz, SixLabors, QPDF, or any P/Invoke / native runtime asset to `src/SmartPdf.Core`.
2. **Permissive licenses only.** Apache-2.0 / MIT only. Never add AGPL or commercial/dual-licensed packages (including SixLabors).
3. **Strict downward namespace dependencies.** Inside `SmartPdf.Core`, dependencies point downward only:
   `Model / Json / Diagnostics -> Layout -> Conformance -> Document -> Content -> {Cos, Fonts, Text, Imaging}`.
   `Fonts`, `Text`, and `Imaging` must not reference `Cos`, `Content`, or `Document`. Enforced by `ArchitectureTests`.
4. **Deterministic output.** Never read wall-clock time (`DateTime.Now`, `DateTimeOffset.UtcNow`) or random generators (`Guid.NewGuid()`, `Random`) when producing PDF bytes. Identical ASTs (and C# AST vs. AST -> JSON -> AST) must emit byte-identical PDFs.
5. **Diagnostics over exceptions.** Content, font, resource, layout, and conformance issues return structured `Diagnostic` entries with a stable code, JSON Pointer path, fix hint, and spec requirement ID. Never throw for document-data errors.
6. **Spec-driven and validator-driven.** Every feature starts from a spec under `docs/specs/` with numbered requirement IDs (e.g. `COS-001/R1`). Tests must tag requirement IDs with `[Spec("COS-001/R1")]`. Never weaken or skip a validator rule to make a test pass.
7. **JSON security boundary.** In JSON mode, external resource loading (files, URLs) is **deny-by-default**. Resources are referenced by logical name and resolved only through an explicit host-provided resolver.
8. **XML docs & AOT safety.** Public APIs require XML `<summary>` docs. Keep `IsAotCompatible` and `EnableTrimAnalyzer` clean with zero warnings (`TreatWarningsAsErrors` is enabled).

## Commands

```bash
# Build everything
dotnet build SmartPdf.slnx

# Fast unit + architecture tests (no external tools required)
dotnet test tests/SmartPdf.Tests/SmartPdf.Tests.csproj

# External validator conformance suite (requires qpdf, verapdf, pdftotext; or run in Docker)
dotnet test tests/SmartPdf.Conformance/SmartPdf.Conformance.csproj

# Run conformance suite in pinned Docker validator image
docker build -t smartpdf-validators -f tools/validators/Dockerfile .
docker run --rm -v "$(pwd):/workspace" smartpdf-validators \
  dotnet test tests/SmartPdf.Conformance/SmartPdf.Conformance.csproj --configuration Release
```

## Definition of Done for Any Feature Slice

1. Spec exists under `docs/specs/<area>/` with numbered requirements (`AREA-NNN/Rn`) and verification methods.
2. Implementation respects namespace boundaries (`ArchitectureTests` green) and AOT/trim analyzers.
3. Unit tests in `SmartPdf.Tests` cover every requirement and carry `[Spec("AREA-NNN/Rn")]`.
4. Conformance tests in `SmartPdf.Conformance` verify output against `qpdf --check`, `veraPDF` (when applicable), and `pdftotext` (for text features), including negative preflight tests where applicable.
5. `docs/specs/STATUS.md` and `schema/smartpdf.schema.json` (when AST changes) are up to date.
