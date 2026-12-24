# ADR-0001: Pure Managed .NET & Single Core Assembly

- **Status:** Accepted
- **Date:** 2026-12-24

## Context

Most .NET PDF creation libraries either wrap native binaries (SkiaSharp, Chromium/Playwright, HarfBuzz, PDFium) or carry restrictive licenses (AGPL, source-available commercial thresholds). Native assets break or complicate Alpine/musl containers, Blazor WASM, mobile, and NativeAOT deployments.

## Decision

1. `SmartPdf.Core` depends **only on the .NET BCL** (zero native binaries, zero third-party runtime packages).
2. All engine subsystems (`Cos`, `Fonts`, `Text`, `Imaging`, `Content`, `Document`, `Conformance`, `Layout`, `Model`, `Json`, `Diagnostics`) live in **one assembly** (`SmartPdf.Core`) separated by namespaces, with downward-only dependencies enforced by `ArchitectureTests`.
3. Split separate NuGet packages only when required by distinct dependencies (`SmartPdf.Signatures`), large font assets (`SmartPdf.Fonts.Default`), or independent scope (`SmartPdf.Svg`).
4. License the repository under **Apache-2.0** (permissive OSI license with explicit patent grant).

## Consequences

- Zero native deployment friction across Linux/Alpine, macOS, Windows, WASM, and NativeAOT.
- We avoid freezing premature `public` internal APIs between engine layers.
- OpenType parsing, subsetting, and shaping must be implemented in pure C# (phased from S0 to S3, with a public `ITextShaper` plug-in seam for callers needing Indic/USE shaping via HarfBuzz).
