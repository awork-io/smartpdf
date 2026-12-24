# Testing & Validator-Driven Development

SmartPdf is **spec-driven and validator-driven**. External open-source validators are our test oracle from Commit #1, while remaining strictly **test-only** (never runtime dependencies).

## Spec-to-Test Traceability

1. Every capability is defined in `docs/specs/<area>/<AREA>-<NNN>-<slug>.md`.
2. Each requirement has a unique ID (e.g. `COS-001/R1`, `FNT-001/R3`) and a declared verification method (`unit`, `validator`, `golden`, `oracle`).
3. Tests reference requirement IDs via `[Spec("COS-001/R1")]`.
4. `docs/specs/STATUS.md` is generated from specs + `[Spec]` test attributes. CI fails if:
   - a requirement marked `implemented` or `verified` has no covering test, or
   - a test references an unknown requirement ID.

## The 4-Gate Validator Matrix

| Tier | Tool / Oracle | What it verifies | When it runs |
|---|---|---|---|
| **Tier 1 (In-process)** | `PdfPig` (Apache-2.0, test-only) + `ArchitectureTests` | Fast structural checks, object inspection, text round-trip, namespace boundary rules | Every `dotnet test` (local + PR) |
| **Tier 2 (Structural)** | `qpdf --check` | Header, xref tables/streams, object streams, stream lengths, encryption, PDF 1.7/2.0 syntax | Every PR (Docker) + local when installed |
| **Tier 2 (Standards)** | `veraPDF` CLI | PDF/A-2b, PDF/A-3b, PDF/A-4, PDF/UA-1, PDF/UA-2 (Matterhorn Protocol) | Every PR (Docker) + local when installed |
| **Tier 2 (Text & Grammar)** | `pdftotext` (Poppler), Arlington PDF Model, Mustang (Factur-X) | Exact Unicode extraction (`ToUnicode` + reading order), PDF grammar, e-invoice XML/AF compliance | Every PR (Docker) |
| **Tier 3 (Visual & Shaping)** | `mutool` + `pdftoppm` golden PNG diffs, `hb-shape` shaping corpus, Unicode UCD (`LineBreakTest.txt`, `GraphemeBreakTest.txt`, `BidiTest.txt`) | Visual regressions across two independent renderers; shaping parity with HarfBuzz & official Unicode test suites | Nightly + targeted local runs |

### Missing Validator Behavior
- **In CI (`SMARTPDF_REQUIRE_VALIDATORS=true`):** A missing validator **fails** the test run.
- **Locally (default):** If a CLI validator (`qpdf`, `verapdf`, `pdftotext`, `mutool`, `mustang`) is not on `PATH`, the test skips with a clear message pointing to `tools/validators/Dockerfile`.

## Negative Preflight Tests

For every conformance rule our preflight engine enforces, we test both sides:
1. **Preflight OFF:** Deliberately emit the non-compliant construct and assert `veraPDF` fails with the expected rule ID.
2. **Preflight ON:** Assert SmartPdf emits a `Diagnostic` mapped to that exact requirement/rule ID before (or instead of) producing an invalid PDF.

## Corpus & Goldens

- `tests/corpus/` — Input documents stored as canonical JSON AST files (also exercises C# <-> JSON parity).
- `tests/golden/` — Expected `pdftotext` outputs, `LayoutReport` JSON snapshots, and approved visual PNGs.

## Pinned Versions

`tools/validators/Dockerfile` pins the Mustangproject CLI (e-invoice validator, Apache-2.0) by version (`MUSTANG_VERSION`, currently 2.27.0, the Maven Central jar) and SHA-256 (`MUSTANG_SHA256`), installed as `mustang`. It pins veraPDF by version (`VERAPDF_VERSION`, currently 1.30.4, greenfield parser) and by the SHA-256 of its installer (`VERAPDF_SHA256`). The image build fails when either does not match. Update both together. `qpdf`, Poppler, and MuPDF come from the Ubuntu 24.04 base image's packages. That MuPDF has no ICC support, so render tests use `mutool draw -N` (no colour management).

## Running Validators Locally

```bash
# Build the pinned validator container once
docker build -t smartpdf-validators -f tools/validators/Dockerfile .

# Run the full conformance suite inside the container
docker run --rm -v "$(pwd):/workspace" smartpdf-validators \
  dotnet test tests/SmartPdf.Conformance/SmartPdf.Conformance.csproj --configuration Release
```
