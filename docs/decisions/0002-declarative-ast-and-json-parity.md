# ADR-0002: Declarative Immutable AST with 1:1 JSON Parity

- **Status:** Accepted
- **Date:** 2026-12-24

## Context

Nested fluent lambda builders (`col.Item().Padding(10).Row(r => ...)`) are hard to diff, error-prone for AI coding agents, cannot be inspected or serialized before rendering, and obscure where layout or conformance failures originate.

## Decision

1. Provide **one canonical public API**: immutable C# `record` nodes with `init` properties, at most one positional argument, and `NodeList<T>` (`[CollectionBuilder]`, structural equality, never null).
2. Treat C# records as the single source of truth and ship first-class `System.Text.Json` source-generated serialization + a committed, drift-tested `schema/smartpdf.schema.json`.
3. Guarantee **deterministic bytes**: C# AST and `AST -> JSON -> AST` must render byte-identical PDFs.
4. Separate Layout from PDF Emission with an immutable **Fragment Tree** that powers layout unit tests, `LayoutReport` telemetry, and automatic PDF/UA semantic tagging.
5. Reference external resources by logical name only; JSON mode is **deny-by-default** for file/URL loading.

## Consequences

- Agents and developers can author PDFs either in clean C# or in schema-validated JSON.
- Structured diagnostics with JSON Pointer paths (`/sections/0/content/2`) and fix hints work identically for C# and JSON inputs.
- No parallel fluent lambda DSL or CSS selector engine to maintain.
