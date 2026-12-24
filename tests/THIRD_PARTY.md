# Third-Party Test Attribution

SmartPdf tests may port test cases from permissively licensed projects. No third-party source code ships in `src/`;
the one bundled third-party data file, a CC0 sRGB ICC profile, is listed in [`NOTICE`](../NOTICE).

## typst/pdf-writer

- **Repository:** <https://github.com/typst/pdf-writer>
- **Commit:** `7177ebad8df558272cbd2c621012b7fe608ca415`
- **License:** MIT OR Apache-2.0 (`LICENSE-MIT`, `LICENSE-APACHE` in that repository)

pdf-writer keeps its tests inline in `src/`. Inputs and expectations were re-written in C#; expected output differs
where SmartPdf serializes differently (compact dictionaries, parentheses always escaped, `\r\n` xref line ends).

| pdf-writer test | SmartPdf test (`tests/SmartPdf.Tests/Cos/`) |
|---|---|
| `src/object.rs` `test_primitive_objects` | `CosSerializationTests`: `Scalars_UsePdfSyntaxWithoutExponents`, `Names_EscapeDelimitersWhitespaceAndNonAscii`, `Strings_UseLiteralForAsciiAndHexForBinary`, `TextStrings_UseUtf16OnlyBeyondPrintableAscii` |
| `src/object.rs` `test_arrays`, `test_dicts` | `CosSerializationTests.Containers_Nest` |
| `src/object.rs` `test_streams` | `CosFlateTests.RawStream_IsWrittenVerbatimWithItsLength` |
| `src/lib.rs` `test_xref_free_list_short` | `CosWriterStructureTests.XRef_ListsConsecutiveObjects` |
| `src/lib.rs` `test_xref_free_list_long` | `CosWriterStructureTests.XRef_LinksUnwrittenObjectNumbersIntoTheFreeList` |
| `src/lib.rs` `test_xref_free_list_duplicate` | `CosWriterStructureTests.Writer_RejectsAnObjectWrittenTwice` |

## Test fonts (`tests/fixtures/fonts/`)

Unmodified copies taken from the `assets/fonts` folder of <https://github.com/LaurenzV/krilla>
at commit `8b288fdbc79a672290dbe133789a09bb86d6a87e`. Test-only; not shipped in any package.

| File | Copyright | License |
|---|---|---|
| `NotoSans-Regular.ttf` | 2022 The Noto Project Authors | SIL OFL 1.1 (`NotoSans-LICENSE.txt`) |
| `DejaVuSansMono.ttf` | Bitstream, Inc.; Tavmjong Bah; DejaVu changes are public domain | Bitstream Vera and Arev font licenses (`DejaVuSansMono-LICENSE.txt`) |

`typst/subsetter` and `LaurenzV/krilla` were read as behaviour references for subsetting, CID font embedding,
XMP metadata, and tagging. No code or test cases were copied from them.

## sRGB ICC profile

`src/SmartPdf.Core/Document/sRGB-v2-magic.icc` is an unmodified copy of krilla's `crates/krilla/icc/sRGB-v2-magic.icc`
(same commit as above; SHA-256 `af4efe28f6d311799865f325ba39184a2e978b113ca74124d60af7de22b105f4`), which comes from
[saucecontrol/Compact-ICC-Profiles](https://github.com/saucecontrol/Compact-ICC-Profiles) under CC0 1.0.
