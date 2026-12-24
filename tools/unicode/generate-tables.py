#!/usr/bin/env python3
"""Writes the Unicode tables of SmartPdf.Core.Text and the matching official test files.

Usage: python3 tools/unicode/generate-tables.py

Downloads one pinned Unicode version from unicode.org and checks every file against its SHA-256.
To update Unicode, change VERSION and the hashes, run this script, and run the tests.
"""

import gzip
import hashlib
import pathlib
import urllib.request

VERSION = "18.0.0"
BASE = f"https://www.unicode.org/Public/{VERSION}/ucd/"
SOURCES = {
    "LineBreak.txt": "ae8cf1970c73f3f1a12d77852df96c4b2b1723ca8b388e36bb5739250c6849de",
    "EastAsianWidth.txt": "a0cf29eacd00cfcaec4381c6b7c281685f18dbb4e7ff82b4076ccb342ca839aa",
    "extracted/DerivedGeneralCategory.txt": "d6b151d2d40ee9b1876d26f417980f45ffae47b6055ccf7203cb31f07a030f94",
    "auxiliary/GraphemeBreakProperty.txt": "0839dcb79e4ac639ecd538b1abf7c9d22e3f9dd265b7e182d33627aa4d75b45a",
    "DerivedCoreProperties.txt": "09c928886a178fcafd93c29e4bd59073a058e5a100b716d425cb563ab50f68c9",
    "emoji/emoji-data.txt": "80d00f8e616a0ef27fd6b8de3b758c06383b5d917e2977709578e68baf733bf1",
    "auxiliary/GraphemeBreakTest.txt": "b0cf047ee94485bbdc846de2b902f5f8a815f6b674f9d04223cddadd91c9df31",
    "auxiliary/LineBreakTest.txt": "fd9ff9eca411080085b41471bba79ae19d9db2e16924f9770b8509f1affd3f95",
    "extracted/DerivedBidiClass.txt": "d9e23222522551348ea1ccfbb4f62efbf98982afb95840f8959c08ed992c5607",
    "extracted/DerivedJoiningType.txt": "e2408ff2c92b175b0f7bf62c989bbb54c7b077528fe31f8d69b96fa09e7d61ed",
    "extracted/DerivedCombiningClass.txt": "ef6b2611cfb660dba3f6b458b9eb4b05f44ed2417302ee7749d7f0f348793121",
    "BidiBrackets.txt": "4b3b62e4a14b84ee752808c810c602534921c09a4a1bf78cfbee566d66c125b3",
    "BidiMirroring.txt": "cd54810ebf52f0e61a730c8b9cb25975de6c85f6d788a559b416afd548923fd6",
    "BidiCharacterTest.txt": "045b24d2c8ab066951bd32fe8c6b4de34647f72b5b1c7df0265f24ab53573e01",
    "BidiTest.txt": "9af2f882a4ab50912e388f069a673b94eacd82fa6d07d20a3ff7f3c759e905aa",
}
TEST_FILES = ["auxiliary/GraphemeBreakTest.txt", "auxiliary/LineBreakTest.txt"]
# Several megabytes each, so they are stored gzipped.
COMPRESSED_TEST_FILES = ["BidiCharacterTest.txt", "BidiTest.txt"]

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCE_DIRECTORY = ROOT / "src" / "SmartPdf.Core" / "Text"
FIXTURES = ROOT / "tests" / "fixtures" / "unicode"
CODE_POINTS = 0x110000

# The UAX #14 classes left after rule LB1 has resolved AI, SG, XX, SA and CJ.
LINE_CLASSES = [
    "AL", "AK", "AP", "AS", "B2", "BA", "BB", "BK", "CB", "CL", "CM", "CP", "CR", "EB", "EM", "EX",
    "GL", "H2", "H3", "HH", "HL", "HY", "ID", "IN", "IS", "JL", "JT", "JV", "LF", "NL", "NS", "NU",
    "OP", "PO", "PR", "QU", "RI", "SP", "SY", "VF", "VI", "WJ", "ZW", "ZWJ",
]
GRAPHEME_CLASSES = [
    "Other", "CR", "LF", "Control", "Extend", "ZWJ", "Regional_Indicator", "Prepend", "SpacingMark",
    "L", "V", "T", "LV", "LVT",
]
INDIC_CLASSES = ["None", "Consonant", "Extend", "Linker"]
BIDI_CLASSES = [
    "L", "R", "AL", "EN", "ES", "ET", "AN", "CS", "NSM", "BN", "B", "S", "WS", "ON",
    "LRE", "LRO", "RLE", "RLO", "PDF", "LRI", "RLI", "FSI", "PDI",
]
# The long names that DerivedBidiClass.txt uses in its @missing lines.
BIDI_DEFAULTS = {"Left_To_Right": "L", "Right_To_Left": "R", "Arabic_Letter": "AL", "European_Terminator": "ET",
                 "Boundary_Neutral": "BN"}
JOINING_TYPES = ["U", "L", "R", "D", "C", "T"]
JOINING_NAMES = ["NonJoining", "LeftJoining", "RightJoining", "DualJoining", "JoinCausing", "Transparent"]


def download(path):
    with urllib.request.urlopen(BASE + path, timeout=60) as response:
        data = response.read()
    digest = hashlib.sha256(data).hexdigest()
    if digest != SOURCES[path]:
        raise SystemExit(f"{path}: unexpected SHA-256 {digest}")
    return data


def properties(data):
    """Yields (first, last, fields) for every data line of a UCD file."""
    for line in data.decode("utf-8").splitlines():
        line = line.split("#", 1)[0].strip()
        if not line:
            continue
        span, *fields = [part.strip() for part in line.split(";")]
        first, _, last = span.partition("..")
        yield int(first, 16), int(last or first, 16), fields


def table(data, default, select=lambda fields: fields[0]):
    values = [default] * CODE_POINTS
    for first, last, fields in properties(data):
        value = select(fields)
        if value is not None:
            values[first : last + 1] = [value] * (last - first + 1)
    return values


def line_values(files):
    classes = table(files["LineBreak.txt"], "XX")
    widths = table(files["EastAsianWidth.txt"], "N")
    categories = table(files["extracted/DerivedGeneralCategory.txt"], "Cn")
    pictographic = table(
        files["emoji/emoji-data.txt"], False, lambda f: True if f[0] == "Extended_Pictographic" else None
    )

    values = []
    for code_point in range(CODE_POINTS):
        name, category = classes[code_point], categories[code_point]
        if name in ("AI", "SG", "XX"):
            name = "AL"
        elif name == "SA":
            name = "CM" if category in ("Mn", "Mc") else "AL"
        elif name == "CJ":
            name = "NS"
        value = LINE_CLASSES.index(name)
        value |= 0x40 if widths[code_point] in ("F", "W", "H") else 0
        value |= 0x80 if category == "Pi" else 0
        value |= 0x100 if category == "Pf" else 0
        value |= 0x200 if pictographic[code_point] and category == "Cn" else 0
        values.append(value)
    return values


def grapheme_values(files):
    classes = table(files["auxiliary/GraphemeBreakProperty.txt"], "Other")
    indic = table(files["DerivedCoreProperties.txt"], "None", lambda f: f[1] if f[0] == "InCB" else None)
    pictographic = table(
        files["emoji/emoji-data.txt"], False, lambda f: True if f[0] == "Extended_Pictographic" else None
    )
    return [
        GRAPHEME_CLASSES.index(classes[cp])
        | (INDIC_CLASSES.index(indic[cp]) << 4)
        | (0x40 if pictographic[cp] else 0)
        for cp in range(CODE_POINTS)
    ]


def bidi_values(files):
    data = files["extracted/DerivedBidiClass.txt"]
    values = ["L"] * CODE_POINTS
    # Unassigned code points take the defaults of the @missing lines; later lines override earlier ones.
    for line in data.decode("utf-8").splitlines():
        if line.startswith("# @missing:"):
            span, name = [part.strip() for part in line[len("# @missing:"):].split(";")]
            first, _, last = span.partition("..")
            for code_point in range(int(first, 16), int(last, 16) + 1):
                values[code_point] = BIDI_DEFAULTS[name]
    for first, last, fields in properties(data):
        values[first : last + 1] = [fields[0]] * (last - first + 1)
    return [BIDI_CLASSES.index(value) for value in values]


def joining_values(files):
    return [JOINING_TYPES.index(value) for value in table(files["extracted/DerivedJoiningType.txt"], "U")]


def combining_values(files):
    return [int(value) for value in table(files["extracted/DerivedCombiningClass.txt"], "0")]


def mirroring_pairs(files):
    return [(first, int(fields[0], 16)) for first, _, fields in properties(files["BidiMirroring.txt"])]


def bracket_entries(files):
    return [(first, int(fields[0], 16), fields[1] == "o") for first, _, fields in properties(files["BidiBrackets.txt"])]


def span(element, name, numbers, width):
    return f"    private static ReadOnlySpan<{element}> {name} =>\n    [\n{rows(numbers, width)}\n    ];\n"


def write_mirroring(pairs):
    write(
        "BidiMirroringTable",
        header("Bidi_Mirroring_Glyph by code point.")
        + "internal static class BidiMirroringTable\n{\n"
        + "    /// <summary>Gets the mirrored code point, or the code point itself when it has none.</summary>\n"
        + "    internal static int Mirror(int codePoint)\n    {\n"
        + "        var index = CodePoints.BinarySearch(codePoint);\n"
        + "        return index >= 0 ? Mirrors[index] : codePoint;\n    }\n\n"
        + span("int", "CodePoints", [first for first, _ in pairs], 4)
        + "\n"
        + span("int", "Mirrors", [mirror for _, mirror in pairs], 4)
        + "}\n",
    )


def write_brackets(entries):
    write(
        "BidiBracketTable",
        header("Bidi_Paired_Bracket and Bidi_Paired_Bracket_Type by code point.")
        + "internal static class BidiBracketTable\n{\n"
        + "    /// <summary>Gets the paired bracket of a bracket and whether the code point opens the pair.</summary>\n"
        + "    internal static bool TryGet(int codePoint, out int paired, out bool opens)\n    {\n"
        + "        var index = CodePoints.BinarySearch(codePoint);\n"
        + "        paired = index >= 0 ? Paired[index] : 0;\n"
        + "        opens = index >= 0 && Opening[index] == 1;\n"
        + "        return index >= 0;\n    }\n\n"
        + span("int", "CodePoints", [first for first, _, _ in entries], 4)
        + "\n"
        + span("int", "Paired", [paired for _, paired, _ in entries], 4)
        + "\n"
        + span("byte", "Opening", [int(opens) for _, _, opens in entries], 1)
        + "}\n",
    )


def header(summary):
    return (
        "// <auto-generated>\n"
        f"// Written by tools/unicode/generate-tables.py from Unicode {VERSION}. Do not edit.\n"
        "// Unicode data: Copyright © 1991-2026 Unicode, Inc., Unicode License V3 (see NOTICE).\n"
        "// </auto-generated>\n\n"
        "namespace SmartPdf.Core.Text;\n\n"
        f"/// <summary>{summary}</summary>\n"
    )


def member(name):
    return "".join(part[0].upper() + part[1:] for part in name.split("_"))


def write_enum(type_name, summary, names):
    members = "\n".join(f"    {member(name)}," for name in names)
    write(type_name, header(summary) + f"internal enum {type_name}\n{{\n{members}\n}}\n")


def rows(numbers, width):
    cells = [f"0x{number:0{width}X}," for number in numbers]
    return "\n".join("        " + " ".join(cells[i : i + 10]) for i in range(0, len(cells), 10))


def write_table(type_name, summary, element, values):
    starts = [cp for cp in range(CODE_POINTS) if cp == 0 or values[cp] != values[cp - 1]]
    body = (
        header(summary)
        + f"internal static class {type_name}\n{{\n"
        + "    /// <summary>Gets the packed properties of a code point.</summary>\n"
        + f"    internal static {element} Lookup(int codePoint)\n    {{\n"
        + "        var index = Starts.BinarySearch(codePoint);\n"
        + "        return Values[index >= 0 ? index : ~index - 1];\n    }\n\n"
        + "    // The first code point of each range with equal properties.\n"
        + f"    private static ReadOnlySpan<int> Starts =>\n    [\n{rows(starts, 5)}\n    ];\n\n"
        + f"    private static ReadOnlySpan<{element}> Values =>\n    [\n"
        + rows([values[cp] for cp in starts], 2 if element == "byte" else 3)
        + "\n    ];\n}\n"
    )
    write(type_name, body)
    print(f"{type_name}: {len(starts)} ranges")


def write(type_name, text):
    (SOURCE_DIRECTORY / f"{type_name}.cs").write_text(text, encoding="utf-8", newline="\n")


def main():
    files = {path: download(path) for path in SOURCES}

    write_enum("LineBreakClass", "UAX #14 line breaking classes, after rule LB1.", LINE_CLASSES)
    write_table("LineBreakTable", "Line breaking properties by code point.", "ushort", line_values(files))
    write_enum("GraphemeBreakClass", "UAX #29 Grapheme_Cluster_Break values.", GRAPHEME_CLASSES)
    write_enum("IndicConjunctBreak", "UAX #29 Indic_Conjunct_Break values.", INDIC_CLASSES)
    write_table("GraphemeBreakTable", "Grapheme cluster properties by code point.", "byte", grapheme_values(files))

    write_enum("BidiClass", "UAX #9 Bidi_Class values.", BIDI_CLASSES)
    write_table("BidiClassTable", "Bidi_Class by code point.", "byte", bidi_values(files))
    write_enum("ArabicJoiningType", "Joining_Type values of the cursive joining scripts.", JOINING_NAMES)
    write_table("ArabicJoiningTable", "Joining_Type by code point.", "byte", joining_values(files))
    write_table("CombiningClassTable", "Canonical_Combining_Class by code point.", "byte", combining_values(files))
    write_mirroring(mirroring_pairs(files))
    write_brackets(bracket_entries(files))

    FIXTURES.mkdir(parents=True, exist_ok=True)
    for path in TEST_FILES:
        (FIXTURES / path.split("/")[-1]).write_bytes(files[path])
    for path in COMPRESSED_TEST_FILES:
        # No name and no time stamp, so that the same input gives the same bytes.
        (FIXTURES / (path + ".gz")).write_bytes(gzip.compress(files[path], 9, mtime=0))


if __name__ == "__main__":
    main()
