# SRD parser spec — version 1 (monster files)

2026-12-04 · Zachary King

Approved by the owner on 2026-12-04. This file is the public spec, committed as docs/specs/srd-parser-v1.md. It cites SRD 5.1 pages only and holds no private content. Rules are 2014 (5e) only.

## 1. Scope and requirements

The SRD parser is a public C# tool that reads the pinned SRD 5.1 PDF and writes the SRD set for library schema version 1: one file, `srd/monster.json`, plus a public extraction report. It reads only the monster stat blocks, creatures and NPCs (SRD 5.1 pp.261–357, 366–394 and 395–403). Everything else in the SRD comes with later schema versions. This spec builds on the approved Library schema spec — version 1 (docs/specs/library-schema-v1.md), whose output shape it must match exactly.

Terms used here: a *glyph* is one drawn character in the PDF, with its font, size and position; a *run* is a stretch of glyphs in one font; *normalization* is the fixed set of text rules in section 4 that turn printed glyphs into stored text; a *mention* is a printed name of another entry inside an entry's text; a *span* marks one mention in stored text (start, length, target).

Requirements (numbered so plans, tests and reviews can cite them):

R1. The parser's only input is the SRD 5.1 PDF committed to the repo, checked against its committed SHA-256 before any page is read. A hash mismatch stops the run.

R2. It reads SRD 5.1 pp.261–357 and 366–403 and nothing else; pp.358–365 hold other chapters and are skipped.

R3. All text comes from glyphs (font name, size, position), never from the PDF's own text-extraction order, because the text rules depend on fonts and positions.

R4. Text is normalized by the numbered rules in section 4, and only by them. Those rules are part of the public library contract: changing, adding or removing one changes the stored text, so it makes a new library version.

R5. Each stat block becomes one `monster` entry with `entryKind` stat-block; each variant sidebar becomes one with `entryKind` variant; the Half-Dragon Template and the Customizing NPCs rules section are skipped and reported as deferred types.

R6. Every field the monster body parses is read from the printed line by the rules in section 6, and the printed form is kept wherever parsing would lose it. A printed number is never recomputed.

R7. Every mention the linking rules count becomes a span (or a field link) as section 7 sets out. A target in the SRD set resolves at parse time; a target whose type isn't in schema version 1, or a name with no SRD entry, is a pending link. No mention is dropped.

R8. Library IDs and part strings come from the frozen slug rule, with the `legendary-` prefix on legendary options.

R9. The parser validates its output with Core's library file validator before writing; any error stops the run and nothing is written.

R10. The same PDF and the same parser code always give byte-identical output on macOS, Windows and Linux. CI regenerates the set and the report from the PDF and fails on any byte difference.

R11. Every run writes a public extraction report (section 8) listing counts, deferred types, unparsed wordings, name-form matches and pending links by kind. It holds no private data and no timestamps.

R12. An optional wording the parser can't read keeps its printed text and is listed as unparsed; CI fails on an unparsed wording that isn't on the committed expected-unparsed list.

R13. Three committed public data files steer the parser: a vocabulary file of SRD names for kinds not in schema version 1, a link-decisions file for mentions that need judgment (section 7), and a named-exceptions file for groups and variants (section 5). All three hold SRD 5.1 names and pages only.

R14. The public set loads into library.db only after the private comparison with expected counts and a page-image check pass (section 8).

## 2. Components and data flow

The parser is a console tool, `tools/SrdParser`, that references Core; its tests are in `tests/SrdParser.Tests`. The library records, the slug rule, the file validator and the name folding live in Core, so the parser, LibraryImport and the app share one copy. The PDF library sits behind one interface, `IPdfGlyphSource`, so replacing it touches one class. Arrows point from a component to what it uses.

```mermaid
flowchart LR
  subgraph Repo[Public repo]
    PDF[SRD 5.1 PDF\nsrd/source, pinned by SHA-256]
    Vocab[Vocabulary file\nsrd/parser/vocabulary.json]
    Decisions[Link-decisions file\nsrd/parser/link-decisions.json]
    Expected[Expected-unparsed and\nexpected-warning files]
    subgraph Tool[tools/SrdParser]
      Glyphs[IPdfGlyphSource\nPDF library adapter]
      Norm[ITextNormalizer]
      Seg[IStatBlockSegmenter]
      Fields[IMonsterBodyReader\nand field readers]
      Linker[IMentionLinker]
      Report[IExtractionReportWriter]
      Runner[SrdParserRunner\nextract and verify]
    end
    Core[Core\nlibrary records, slug rule,\nvalidator, name folding]
    Json[SRD set\nsrd/monster.json]
    Rep[Extraction report\nsrd/reports]
    Import[tools/LibraryImport]
  end
  Db[(library.db)]
  Runner --> Glyphs --> PDF
  Runner --> Norm
  Runner --> Seg
  Runner --> Fields
  Runner --> Linker
  Runner --> Report
  Linker --> Vocab
  Linker --> Decisions
  Report --> Expected
  Runner --> Core
  Runner -->|writes| Json
  Report -->|writes| Rep
  Import --> Core
  Import -->|reads| Json
  Import -->|builds| Db
```

Data flow for one run, in order. Each step's output is the next step's only input, and nothing is written to disk until step 9.

1. **Pin.** Read `srd/source/srd-5.1.pdf`, compute its SHA-256 and compare it with `srd/source/srd-5.1.pdf.sha256`. On a mismatch, stop with: `The SRD 5.1 PDF's SHA-256 is {actual}; the repo pins {expected}. Restore the pinned file; the parser reads no other.`
2. **PDF → glyph runs.** For each page in the ranges of R2, `IPdfGlyphSource` returns every glyph with its Unicode text, font name, font size, bounding box and baseline. Glyphs are kept in content order with their positions; no reading order is assumed yet.
3. **Glyph runs → normalized text.** `ITextNormalizer` applies section 4: it drops stray glyphs and footers, groups glyphs into lines by baseline, orders lines into columns, inserts word spaces by gap width, maps characters (hyphens, minus signs, apostrophes, separators) and yields styled runs (text plus bold, italic, font family, size) on numbered lines.
4. **Normalized text → stat blocks.** `IStatBlockSegmenter` finds headings, stat blocks, variant sidebars, group headings, description paragraphs and skipped content (section 5). Each stat block becomes a `RawStatBlock`: its heading, its printed field lines, its section blocks (traits, Actions, Reactions, Legendary Actions) and its pages.
5. **Stat blocks → fields and parts.** `IMonsterBodyReader` reads each field line and each part with the field readers of section 6 (type line, Armor Class, hit points, speed, abilities, saving throws, skills, damage defenses, condition immunities, senses, languages, challenge, usage, spellcasting, legendary introduction). Readers return the parsed value plus the printed text; a wording a reader can't parse becomes an unparsed item.
6. **Fields and parts → links and spans.** `IMentionLinker` finds mentions in every text block and linkable field (section 7), using the set's own entry names, the vocabulary file and the link-decisions file, and returns spans and field links with targets: entry links inside the set, closed sets, allowed sets, or pending links.
7. **IDs.** Core's slug rule makes each library ID and part string; the parser checks parts are unique within each entry (V-ID-4) and prefixes legendary parts.
8. **Validation against the schema.** The finished file object goes through Core's `ILibraryFileValidator` (the JSON Schema plus every V-rule the parser checks, library schema spec section 7). Any error stops the run; nothing is written.
9. **Files and report.** The file is serialized with the fixed formatting of section 3 and written to `srd/monster.json`; the report (section 8) is written to `srd/reports/extraction-report.json` and `srd/reports/extraction-report.md`. In verify mode both go to a temporary folder and are compared byte for byte with the committed copies.

## 3. Input, pinning and determinism

The input is one file: the official CC-BY-4.0 release of SRD 5.1, the PDF whose p.1 prints the attribution statement the app reproduces (SRD 5.1 p.1). It is committed under CC-BY-4.0, so anyone can rebuild the SRD set. The parser reads pages by their printed numbers, which equal the PDF's page numbers.

| Path | What it holds |
| --- | --- |
| `srd/source/srd-5.1.pdf` | The pinned PDF, committed as a plain Git file (no Git LFS) |
| `srd/source/srd-5.1.pdf.sha256` | Its SHA-256 as 64 lowercase hex characters and one LF, recorded by the owner |
| `srd/parser/vocabulary.json` | SRD names for kinds not in schema version 1 (section 7) |
| `srd/parser/link-decisions.json` | Mentions that need judgment (section 7); named-exceptions.json beside it holds the group and variant exceptions (section 5) |
| `srd/parser/expected-unparsed.json` | Wordings allowed to stay unparsed (section 8); the goal is empty |
| `srd/parser/expected-warnings.json` | Printed numbers that creature-rules lint will warn on (section 8) |
| `srd/monster.json` | The SRD set's monster file, generated |
| `srd/reports/extraction-report.json` and `.md` | The public extraction report, generated |

**Page ranges.** Monsters A–Z (SRD 5.1 pp.261–357), miscellaneous creatures (pp.366–394) and nonplayer characters (pp.395–403). A page holding the end of one range and the start of the next is read once. pp.358–365 are skipped.

**Commands.** Run from the repo root; each exits 0 on success and 1 on any failure, printing the reason.

- `dotnet run --project tools/SrdParser -- extract` writes the set and the report in place.
- `dotnet run --project tools/SrdParser -- verify` writes both to a temporary folder, compares them byte for byte with the committed files, and on a difference prints the first differing file, line and column. It changes nothing in the repo.

**Determinism rules.** The same PDF and code give the same bytes on every system:

1. Every sort is ordinal (by UTF-16 code unit), never culture-aware; every number is formatted with the invariant culture.
2. Entries are sorted by library ID; within an entry, parts keep printed order; spans are sorted by start.
3. Positions are compared with fixed tolerances (named constants in the contract), never exact floating-point equality, and are rounded to 0.01 pt before any comparison that decides order.
4. Nothing reads the clock, the machine name, environment variables or file-system order; no output holds a timestamp or a local path.
5. Output formatting is the library schema spec's (section 6): properties in schema order, optional properties left out when empty, 2-space indent, UTF-8 without a byte-order mark, LF line endings, one final newline. The report uses the same rules.
6. Hash-set and dictionary iteration order never reaches the output; every collection is sorted first.

**CI regeneration check.** The existing build job runs `verify` on ubuntu-latest, windows-latest and macos-latest for every push and pull request, so the check names don't change. It fails on a hash mismatch, any byte difference, a validation error or a new unparsed wording. This is the enforcement map's "SRD set is reproducible" check. A pull request that changes the parser commits the regenerated set and report with it, so every change to the data shows as a reviewable diff.

## 4. Text normalization contract

These rules turn printed glyphs into stored text, and they are the only changes the parser makes to the printed words. Link spans count UTF-16 code units in the text these rules produce, so the rules are part of the public library contract: changing, adding or removing a rule changes stored text and makes a new library version. Each rule names the SRD 5.1 page where its case is printed (where several pages show it, a range). Each rule gets its own unit test (section 10). G, T and B are named constants in code and tests, set from the first extraction (placeholders, PH).

**Positions and lines**

N1. Glyphs, not extracted text. Text is built from each glyph's Unicode value, font name, font size and position; the PDF's own extraction order is never used (SRD 5.1 pp.261–403).

N2. Page furniture. Running footers and page numbers are dropped by their position on the page, not by their font (SRD 5.1 pp.1–2).

N3. Stray glyphs. A space glyph from a second subset of a body font that sits off the baseline at a column's left edge, inside the first letter of a line, is dropped before characters are ordered (SRD 5.1 pp.83, 85, 89, 205).

N4. Lines by baseline. Glyphs are grouped into lines by baseline within tolerance B (PH), not by the bottoms of their boxes; a bullet printed about 1 pt off its text line joins that line (SRD 5.1 pp.75, 252–253, 358).

N5. Reading order. A page is read left column, then right column, top to bottom. Text that runs across a column or page break continues the same block (SRD 5.1 pp.382–394).

N6. Word gaps. Runs are joined by position. A space is inserted only where the gap between two glyphs is at least G (PH) times the font size; no space is added at a font change, and a narrower gap inside a word is closed (SRD 5.1 pp.99, 171, 280–305).

**Characters**

N7. Separators. Any sequence of tab, carriage return, space, no-break space, the four-code-point separator glyph or U+2028 becomes one U+0020 (SRD 5.1 pp.85, 254–260, 364).

N8. Hyphen sequences. A printed hyphen made of U+002D, U+00AD and U+2010, with or without U+2011, in three- or four-character sequences, becomes one U+002D (SRD 5.1 pp.195–205, 280–305, 305–329). This includes the single glyph carrying U+002D, U+00AD and U+2010 in "non-good" and "non-lawful" (SRD 5.1 pp.396, 397, 398, 402). The target character, U+002D, is this spec's choice.

N9. Minus signs. U+2212 stays U+2212. An en dash standing for a minus between two terms of a dice expression ("1d4 – 1") becomes U+2212 (SRD 5.1 pp.280–305, 382–394). Field readers read U+2212 as a negative sign.

N10. Ranges. An en dash in a range, as in "Recharge 5–6", stays U+2013 (SRD 5.1 pp.280–305).

N11. Apostrophes. U+02BC printed in a font the page renderer lacks becomes U+2019 (SRD 5.1 pp.90, 232, 358). A straight apostrophe, U+0027, is stored as printed; name matching treats U+0027 and U+2019 as equal and the report lists each such match (SRD 5.1 p.109).

N12. Dashes. U+0336 standing for a dash becomes U+2014 (SRD 5.1 p.90). A printed em dash, such as a Languages line's "—", stays.

N13. Kept as printed. Straight and curly quotation marks, ×, ½, asterisks, a missing final period and printed misprints are stored exactly as printed: "It the target" for "If the target" (SRD 5.1 pp.366–382), the Aboleth's "reach 10 ft. one target" with no comma (p.261), "an 90-foot line" (p.291), and the Werebear's "bear and hybrid form" in its Armor Class beside "bear or hybrid form" in its Speed (p.326). Also SRD 5.1 pp.254–260, 359.

**Joining**

N14. Line ends. Lines of one paragraph join with one U+0020, except that a line ending in a hyphen (after N8) or an em dash joins the next line with no space, keeping the hyphen or dash (SRD 5.1 pp.4, 143, 366–382).

N15. Paragraphs. Paragraphs inside one text block are separated by one U+000A. A new paragraph starts at a printed indent or a vertical gap of at least T (PH) times the line height; a second, indented paragraph inside an action is a new paragraph (SRD 5.1 pp.366–382). A printed indent itself (leading spaces or a separator glyph) is dropped (SRD 5.1 pp.75, 358).

N16. Trimming. Every stored text, name and printed field is trimmed of leading and trailing spaces, and has no run of two or more spaces.

**Names and run-ins**

N17. Feature names. A trait, action, reaction or legendary option starts with a bold-italic run-in, or a bold one for legendary options, breath-weapon options, roars and the basilisk's Petrifying Gaze (SRD 5.1 pp.261, 265, 291–303). Its name ends at the first period, whether that period sits inside the run, outside it, alone in bold italic or in roman (SRD 5.1 pp.305–329), as in the Clay and Flesh Golems' absorption traits, the Iron Golem's, the Purple Worm's Tunneler, and the Shambling Mound's and Shield Guardian's run-ins (SRD 5.1 pp.316, 317, 341, 345). The part's text starts after that period and the space after it.

N18. Parentheticals in names. A usage or cost parenthetical at the end of a feature name, such as "(Recharge 5–6)", "(3/Day)" or "(Costs 2 Actions)", is removed from the stored name and kept in the part's usage or cost, with its printed form (SRD 5.1 pp.259, 261). A form note, such as "(Humanoid or Hybrid Form Only)", "(Hag Form Only)" or "(Bite in Beast Form)", is removed the same way and kept as the part's formCondition text (SRD 5.1 pp.273, 278, 320, 327–329, 333, 337, 349, 353).

**Unicode**

N19. Normal form. Every stored string is Unicode NFC. A character outside the Basic Multilingual Plane stops the run (library schema spec, R7).

## 5. Stat-block segmentation

Segmentation splits the normalized pages into stat blocks, variants, group headings, descriptions and skipped content. Headings and blocks are told apart by font, size and position, never by a list of names, except for the named exceptions below, which are kept in the committed file `srd/parser/named-exceptions.json` with their pages.

**A stat block** starts at a heading in the stat-block name font that is followed by an italic type line (size, type, tags, alignment), which may wrap onto a second line (SRD 5.1 pp.305–329). It runs until the next heading of any kind. Inside it, the parser recognizes, in printed order:

- the field lines, each opened by its bold label: Armor Class, Hit Points, Speed, the six ability scores, Saving Throws, Skills, Damage Vulnerabilities, Damage Resistances, Damage Immunities, Condition Immunities, Senses, Languages and Challenge (stat-block fields, SRD 5.1 pp.254–260). A label may be split across fonts ("Sense" + "s", "Hit Point" + "s") and a field label may start partway through a line that ends another field, as the Wereboar's Senses label follows the end of its Damage Immunities line; both are read by position (SRD 5.1 pp.305–329, 327, 329–357, 395–403). Senses, Languages and Condition Immunities lines that wrap continue the field (SRD 5.1 pp.366–394).
- the traits: every run-in after the Challenge line and before the first section heading;
- the section headings Actions, Reactions and Legendary Actions, each followed by its run-ins. A block with no Actions section is valid (SRD 5.1 p.372).

**Description paragraphs** printed after a stat block, in the description font, are not part of the stat block; they become the entry's envelope `text` (SRD 5.1 pp.366–381). A page holding only the end of a description continues it (SRD 5.1 pp.382–394). Bold names inside a description are not entries.

**Group headings.** A heading whose only content is stat blocks is a group heading: it is not an entry, gets no ID and isn't counted, but each member's `group` field holds its printed name and slug (for example Angels, Demons and Devils, SRD 5.1 pp.261, 270, 274). Membership follows the type rule: a stat block printed under a group heading belongs to the group while its creature type matches the group's members, and a block of another type stands alone. The goblin, printed under the Giants heading, stands alone (SRD 5.1 p.315). Named exceptions override the type rule, and every one is in `named-exceptions.json`:

| Stat block | Result | Page |
| --- | --- | --- |
| Dragon Turtle | Stands alone, though printed after the metallic dragons | SRD 5.1 p.303 |
| Night Hag | Belongs to Hags, though a fiend among fey hags | SRD 5.1 p.319 |
| Specter | Stands alone, though printed after the skeletons | SRD 5.1 p.346 |
| Vampire Spawn | Belongs to Vampires, without the vampire's shapechanger tag | SRD 5.1 p.354 |

Where a group heading has sub-group headings under it (the dragons), a member's `group` holds the innermost heading it is printed under. (Owner, 2026-12-04.)

**Variants.** A sidebar heading that starts "Variant:" and carries rules text of its own but no stat block is an entry with `entryKind` variant and a `variant-of` parent link to its stat block. Its ID slug comes from the whole heading (`5e14:monster:srd51:variant-diseased-giant-rats`). The parent is the stat block it is printed after, except for one named exception: "Variant: Insect Swarms", printed after the swarm of ravens, belongs to the swarm of insects; its four kinds stay as text with no IDs (SRD 5.1 pp.378, 389–391). A sidebar's title is in the page-number font and its text in a smaller sans-serif font; a sidebar printed away from its parent is still matched to it by the rule above (SRD 5.1 pp.366–394). A variant holds only the fields it prints.

**Skipped and reported as deferred types** (no entry is written; each is listed in the report with its page and deferred type):

| Printed content | Deferred type | Page |
| --- | --- | --- |
| Half-Dragon Template | template | SRD 5.1 pp.320–321 |
| Customizing NPCs | rule | SRD 5.1 p.395 |

The template's printed example, the half-red dragon veteran, is a normal stat block; its `templateExample` holds a pending template link and an entry link to the Veteran as its base (SRD 5.1 pp.320–321, 403).

**Stat blocks printed inside magic items** are not on these pages and are not read in version 1.

## 6. Fields and parts

Each field reader takes one printed field (after section 4) and returns the parsed value and the printed text. If a required field (size, creature type, alignment, Armor Class, hit points, speed, ability scores, challenge) can't be read, the run stops with the stat block's name, page and the printed line. If an optional wording can't be read, its printed text is kept and it is listed as unparsed (section 8). Attack bonuses, reach, range, damage dice and save DCs are not parsed in version 1; they stay in the part's text with spans (library schema spec, section 10).

| Field | Printed form read | Stored as |
| --- | --- | --- |
| Type line | `<size> <type> (<tags>), <alignment>`, italic, possibly wrapped (SRD 5.1 pp.305–329); on the Kraken, Mummy and Unicorn the comma and the space after it are set in bold italic, and the reader inserts no extra space at that font change (SRD 5.1 pp.324, 333, 351) | `size`; `creatureType` (pending link, kind creature-type); `typeTags`; `alignment` |
| Swarm type line | `<size> swarm of <size> <type plural>`, as in "Medium swarm of Tiny beasts" (SRD 5.1 pp.389–391) | `size` Medium, `swarm.memberSize` Tiny, `creatureType` beast |
| (any race) tag | the NPC type tag "(any race)" (SRD 5.1 pp.395–403) | `raceChoice`: a filter of kind race with no terms; not a type tag |
| Alignment | one of the ten values; five placeholders (any alignment, any non-good, any non-lawful, any evil, any chaotic alignment); one weighted pair (SRD 5.1 pp.255, 312) | `value` or null, `printed`; the weighted pair stores null plus each value with its percent. The hyphen in "non-good" is a hyphen sequence (N8) |
| Armor Class | a list: a value with its source in parentheses, then any further value with its condition (SRD 5.1 p.264); a spell-conditioned second value inside the parentheses, "11 (16 with barkskin)" and "12 (15 with mage armor)" (pp.304, 395, 398, 400); a first value with a form condition and no source, "10 in humanoid form, 11 (natural armor) in bear and hybrid form" (pp.326–328) | `armorClass` items; first is the default, with no condition or a form condition; a spell-conditioned value is a later item whose condition holds the spell span; armor, shield and spell names in a source are spans; "natural armor" stays text |
| Hit Points | `<average> (<dice>)` | `average`, `dice` as printed (N9 for a minus) |
| Speed | comma-separated modes; the first, with no mode word, is walking; `fly N ft. (hover)`; `0 ft.`; a form speed such as "30 ft. (40 ft. in wolf form)", where one note can hold several modes, "30 ft. (40 ft., climb 30 ft. in bear or hybrid form)" (SRD 5.1 pp.256, 264, 326–328) | `speed.printed`; `modes`: mode word (or walk), feet, `hover`, and `condition` text for a form speed, repeated on each mode the note covers |
| Ability scores | six columns, each `<score> (<modifier>)`, in the fixed order Strength to Charisma | six items keyed by the fixed ability IDs, read by column position, with the printed modifier |
| Saving Throws | `<ability abbreviation> +N`, comma-separated | `ability` ID and `bonus`; the abbreviation map is an open item (section 11) |
| Skills | `<skill> +N`, comma-separated; a conditional bonus in parentheses (SRD 5.1 pp.329–357) | skill link (pending, kind skill), `bonus`, optional `condition` text |
| Damage defenses | items separated by semicolons; see the wording table below | `damageVulnerabilities`, `damageResistances`, `damageImmunities` |
| Condition Immunities | comma-separated names, possibly wrapped | pending links, kind condition |
| Senses | sense entries and `passive Perception N` (SRD 5.1 p.256) | `senses.text` with a span over "Perception" to the Perception skill; `passivePerception`; sense names stay text |
| Languages | see the languages list below | `languages` |
| Challenge | `<rating> (<XP> XP)`, XP possibly with a thousands comma; CR 0 can print 0 XP (SRD 5.1 pp.258, 372) | `challenge.rating` (one of the 34 printed values) and `xp` as an integer |

**Damage defenses.** Each semicolon-separated item is one damage modifier: its damage-type words are pending damage-type links, and the whole item is kept as `printed` with spans. The recorded wordings are:

- a resistance or immunity that magical attacks bypass ("nonmagical"), and one that silvered or adamantine weapons bypass; both printed devil wordings for silvered weapons map to the same `bypassedBy` (SRD 5.1 pp.274, 354–356);
- a qualifier the app can't evaluate, kept as `qualifierText`, such as the rakshasa's vulnerability to piercing from magic weapons wielded by good creatures (SRD 5.1 p.341);
- the archmage's "damage from spells", stored as `damageSource` spell with no damage type, and "(from stoneskin)", stored as `provenance` text with a span to the spell (SRD 5.1 p.395);
- the singular label "Damage Resistance", read as Damage Resistances (SRD 5.1 p.395).

Any other wording is unparsed. The full printed wording table, with pages, is an open item for the SRD project (section 11).

**Languages.** Comma-separated language names are pending language links, each with a span; "—" is an empty list; "all" is a closed set of every language; "understands … but can't speak" sets `understandsOnly`; "telepathy N ft." sets `telepathyFeet`; an open choice ("any languages it knew in life", "plus up to five other languages") is a `choice` filter of kind language with no terms. A language printed only in stat blocks, with no SRD entry, is a pending link too. The reader also handles these printed wordings: a telepathy range with a parenthetical limit, "telepathy 60 ft. (works only with creatures that understand Abyssal)" (SRD 5.1 p.270), kept as text with a span on the language; a form limit such as "(can’t speak in bear form)", kept as text (pp.326–328); "understands … but doesn’t speak it", "… but can’t speak it" and "… but can’t speak them", which set understandsOnly (pp.321, 323, 368, 375, 377); "any one language (usually Common)" and "any two", "four" or "six languages", a choice filter of kind language with Common a span (pp.395–403); "Druidic plus any two languages" and "Thieves’ cant plus any two languages", a class-feature link plus a choice (pp.396, 399); "Common plus up to five other languages", a link plus a choice (p.325); and three wordings kept as text with understandsOnly where they say so: "understands the languages of its creator but can’t speak" (pp.315–317, 322), "one language known by its creator" (p.366) and "understands commands given in any language but can’t speak" (p.345).

**Parts.** Traits, actions, reactions and legendary options are monster parts, in printed order. `partKind` comes from the section heading (no heading means trait). The name follows N17 and N18, and the `part` string is the slug of the stored name; legendary options take the `legendary-` prefix (`#legendary-tail-attack`). An action named for a weapon (Scimitar, Shortbow) has a `weapon` link: the name goes through the equipment name map in the vocabulary file, so "Hand Crossbow" and "Light Crossbow" reach the rows printed "Crossbow, hand" and "Crossbow, light" (SRD 5.1 pp.305–329, 395–403); it is a pending equipment link in version 1. The weapon link reads the name after N18, so "Hand Crossbow (Humanoid or Hybrid Form Only)" also reaches the "Crossbow, hand" row. An action with a second paragraph keeps both (N15). Hits with no dice, a DC with no fixed value, and range forms such as "20 ft./60 ft." and "ranged 150/600 ft." stay in text (SRD 5.1 pp.305–357, 395–403).

**Options that share a usage.** The bold options printed inside a metallic dragon's Breath Weapons action are flat parts (`#fire-breath`) whose `parentPart` is `breath-weapons`, which holds the recharge (SRD 5.1 pp.291–303). The androsphinx's three roars are `#first-roar`, `#second-roar` and `#third-roar` with `parentPart` `roar`, which holds the 3/Day usage (SRD 5.1 pp.347–354).

**Usage notations** (in a part's name, after N18):

| Printed | Stored |
| --- | --- |
| `Recharge N–6, Recharge 6` | kind recharge, `rechargeMin` 5, `rechargeMax` 6 for "Recharge 5–6" (SRD 5.1 pp.280–305); "Recharge 4–6" gives 4 and 6 (pp.306, 307, 368); "Recharge 6" gives 6 and 6 (pp.265, 273, 277, 311, 317, 331–332) |
| `N/Day` | kind per-day, `count` N; in a trait name too, as in "Innate Spellcasting (1/Day)" (SRD 5.1 pp.329–357) |
| `Recharges after a Short or Long Rest` | kind rest, `rest` short-or-long; the rules spell it "Recharge after a Short or Long Rest", and both map to the same value (SRD 5.1 p.259) |
| `1/Turn` | kind per-turn, `count` 1 (SRD 5.1 pp.395–403) |
| `Costs 2 Actions`, `Costs 3 Actions` | not a usage: the legendary option's `cost` 2 or 3; no cost means 1 (SRD 5.1 p.261) |

Every usage keeps `printed` exactly as stored text shows it. Any other notation is unparsed.

**Spellcasting.** A trait named Spellcasting or Innate Spellcasting gets a `spellcasting` object. Its lines become pools:

- "At will:" is an at-will pool; at-will spells named in the trait's opening sentence form one too (SRD 5.1 pp.395–403);
- "N/day each:" is a per-day pool with `each` true; "N/day:" listing several spells without "each" is one shared pool (SRD 5.1 p.310);
- "Nth level (K slots):" is a slots pool with `slotLevel` N and `count` K, stored as printed even where it differs from a class table (SRD 5.1 pp.334, 395); cantrips are at-will;
- spell names are found by italic type, including a name whose first letter isn't italic or that is split across lines (SRD 5.1 pp.329–357); an asterisk after a name or its comma stays in the text, outside the span (SRD 5.1 pp.395–403);
- a class named in the trait ("the following cleric spells") is a pending class link in `class`; "Nth-level spellcaster" stays text.

Each pool spell is a pending spell link with a span over the same name in the trait's text (V-LNK-6).

**Legendary introduction.** The paragraph after the Legendary Actions heading is `legendaryIntro.text`; `count` is read from "can take N legendary actions" and must match it (V-MON-8; SRD 5.1 p.261).

**Never written in the SRD set:** `lair` (no SRD 5.1 stat block prints lair actions or regional effects; the only lair text is the rules on SRD 5.1 p.260).

## 7. Links and spans

Whenever an entry names another entry, it stores a link (library schema spec, section 4). The parser finds mentions with a rule-based matcher, applies the committed link-decisions file where a mention needs judgment, and writes spans over the stored text of section 4. Spans are regenerated on every run and never hand-edited.

**Where mentions are looked for.** Every text block: part text, the legendary introduction, Armor Class sources, damage-defense items, Senses, Languages, skill conditions, speed conditions and description paragraphs. Field links (creature type, skills, condition immunities, languages, spell pools, a part's `weapon`, a spellcasting `class`) are made by the field readers of section 6 and count as mentions too, so a weapon link counts as an equipment mention. Structural links (a variant's parent, `parentPart`, `group`, a template example's template and base) are not mentions. Headings store no link, even when a heading contains another entry's name.

**Name sources.** A mention is matched against three sets of names:

1. the monster entries this run builds (their headings), plus each group heading for group plurals;
2. the vocabulary file `srd/parser/vocabulary.json`: for each kind not in schema version 1 (spell, condition, skill, language, damage-type, creature-type, equipment, class, class feature, race, rules section and plane; class features are pending links of kind class with part kind class-feature, and rules sections are kind rule), the names SRD 5.1 prints as headings or table rows, each with its page, plus the equipment name map (printed form → row name). A kind's list is deleted from the file when its type ships and its entries take over. Every name in it is printed in SRD 5.1 with its page, so the leak check passes;
3. names SRD 5.1 prints with no SRD entry, which become pending links; these are listed in the vocabulary file's `notInSrd` section with their page and kind, and each is on the leak check's allow-list.

**Mention forms.** A mention counts when it uses an entry's heading name, a plural, a case variant, or the same name with a different hyphen, space or apostrophe form; each form-variant match is listed in the report. A span covers exactly the printed words. Spell names are recognized only in italics, except in a span the link-decisions file adds.

**What stays text.** These follow the recorded linking rules and are applied by the matcher; anything the matcher can't decide goes in the link-decisions file:

- a stat block's name for itself ("the dragon") and fellow creatures of its own kind named in passing are self-references; a creature a trait creates or calls ("a new shadow") links to its entry;
- words that only resemble an entry, game terms used in passing, and names used only for how something looks or sounds;
- action names that are also spell names, and "as if concentrating on a spell", are not spell links;
- a creature-type word used as flavor stays text, while one that names creatures links;
- a creature word with no SRD heading in a description stays text, unless it is a form, summon or choice the app must resolve, which is a pending link.

**Targets.**

| The mention names | Stored target |
| --- | --- |
| a monster in this set | entry link to its ID, resolved now |
| a group, by its plural (angels, demons, vampires) | closed set of that group |
| a plural that is both a creature type and a group heading | creature-type link, unless the text names the group's members |
| a kind not in schema version 1 | pending link: printed name and kind |
| a name SRD 5.1 prints with no SRD entry | pending link: printed name and kind |
| "Languages all" | closed set of every language |
| a choice (a shape-change form list, a summon of a type and CR) | allowed set: a list, or a filter with creature type, CR and size |
| a magic item named with its base | two links on one span |

A pending link's printed name equals the words its span covers (V-SPN-3). Because the parser resolves every target inside the set, no pending link of kind monster points at a name the set holds; the report checks this (section 8).

**The link-decisions file.** Each row names one mention by stat block ID, part (or field), the printed words and their occurrence number in that text, and gives its result: `text` (no link), or the target. Every row carries its SRD 5.1 page and a one-line reason. The matcher applies the file after its own rules, and the report lists every row with whether it matched; a row that matches nothing fails the run, so a stale row can't hide. Rows are reviewed in the pull request like code.

**Name-matching rule for LibraryImport.** When library.db is built, a pending link resolves when exactly one entry has the link's kind (and part kind, if any) and a name equal to the printed name after folding. Folding, defined once in Core and used by the parser too, is:

1. Unicode NFC;
2. invariant case folding;
3. U+0027 and U+2019 treated as the same character;
4. every hyphen form (after N8) treated as U+002D;
5. any run of spaces treated as one space, and leading and trailing spaces dropped.

The equipment name map and any aliases are applied before the comparison. There is no stemming or plural guessing: a plural reaches its entry only through a recorded mention form. Zero matches or more than one leave the link pending and listed in the import report; a campaign reference never points at a pending link.

## 8. The extraction report

Every run writes the report twice with the same content: `srd/reports/extraction-report.json` for checks and `extraction-report.md` for reading. Both are committed and regenerated byte for byte with the set. The report holds the parser's own counts and lists only; it holds no expected counts, no comparison and no private data.

**Sections of the report**, in this order:

1. **Header:** schema version, the PDF's SHA-256, the normalization contract's rule numbers (N1–N19) and the constants G, T and B with their values. No timestamp, version of the tool or machine detail.
2. **Counts by page range**, one row each for SRD 5.1 pp.261–357, 366–394 and 395–403: stat blocks, variants, deferred items, and parts by kind (traits, actions, action options with a `parentPart`, reactions, legendary options).
3. **Entries:** one line per entry: ID, page, entry kind, group, and part counts.
4. **Groups:** each group heading with its member IDs, the stand-alone blocks printed under a group heading, and each named exception applied.
5. **Deferred:** each skipped item with its page and deferred type (template, rule).
6. **Links by kind:** mentions counted by target kind and status (resolved in the set, closed set, allowed set, pending), with field links and spans counted together, and a weapon link counted as an equipment mention.
7. **Pending links:** each distinct printed name with its kind and the number of mentions.
8. **Form-variant matches:** each mention matched through a hyphen, space or apostrophe variant, with its entry, page and both forms.
9. **Link decisions:** each row of the link-decisions file and whether it matched.
10. **Unparsed:** each optional wording a reader couldn't parse: entry, field or part, page and the printed text, marked expected or new.
11. **Lint warnings:** creature-rules lint results, marked expected or new. Empty in version 1 (see below).

Order inside each section is by library ID, then printed order, so the report is deterministic.

**Expected lists.** Two committed files decide which items may appear without failing CI:

- `srd/parser/expected-unparsed.json` lists wordings that may stay unparsed (entry ID, field or part, printed text, page). Any new unparsed item fails `verify`. The target is an empty file.
- `srd/parser/expected-warnings.json` lists printed numbers that don't follow the creature-rules formulas: entry ID, field, printed value and page, one row per printed value, so the extraction report can mark each lint warning expected or new. In the SRD-only CI build, a lint warning that isn't on the list fails the build. The lint itself is creature rules, which belong to the 2014 ruleset project (IRuleset), not to the parser, so it arrives with the ruleset seam; until then section 11 of the report is empty and this check is a gap in the enforcement map.

**The private comparison.** The public report is compared with expected counts outside the repo, in the SRD Claude project, which holds those counts privately. That project compares the report's counts by page range, parts by kind, groups and named exceptions, deferred items, links by kind and the expected-warning list, and checks the printed page image of every 10th stat block in each page range (a fixed seed chooses the starting block) plus every entry the report flags. Any disagreement is a library bug: the page wins. When everything passes, the owner records the accepted library version string in `srd/accepted-version.txt` in a pull request. LibraryImport loads an SRD set only if the version it computes equals that string, and CI checks the same, so a regenerated set must be accepted again before it is imported.

## 9. C# interfaces and records

Design only: signatures with no implementations, to be checked by the compiler when the parser is built. The parser's types are in the namespace `CampaignBuilder.SrdParser`; the shared pieces (slug rule, name folding) go in Core beside the library records of the library schema spec (`CampaignBuilder.Core.Library`). Every component receives its dependencies through its constructor, so each can be tested alone with fakes. Methods that touch files say so in their names (`Read`, `Write`); everything else is a pure function of its inputs.

```csharp
// ---- Core (CampaignBuilder.Core.Library): shared with LibraryImport and the app ----
public static class Slug
{
    // The frozen slug rule: fold accents, lowercase, × -> by, + -> plus, minus sign -> minus,
    // drop apostrophes, every other character outside a-z and 0-9 a separator, collapse and trim.
    public static string FromName(string printedName);
}

public static class NameFolding
{
    // Section 7: NFC, invariant case folding, U+0027 = U+2019, hyphen forms = U+002D, spaces collapsed.
    public static string Fold(string name);
}

// ---- Parser (CampaignBuilder.SrdParser) ----

// Step 2: the only type that knows the PDF library.
public interface IPdfGlyphSource
{
    int PageCount { get; }
    IReadOnlyList<PdfGlyph> ReadPage(int pageNumber);   // printed page number
}
public sealed record PdfGlyph(string Text, string FontName, double FontSize,
    double Left, double Right, double Top, double Bottom, double Baseline);

// Step 1: pinning.
public interface IPinnedPdf
{
    PinResult CheckPin(string pdfPath, string sha256Path);   // reads both files
}
public sealed record PinResult(bool Matches, string ActualSha256, string ExpectedSha256);

// Step 3: section 4's rules.
public interface ITextNormalizer
{
    NormalizedPage Normalize(int pageNumber, IReadOnlyList<PdfGlyph> glyphs);
}
public sealed record NormalizationConstants(double WordGap, double ParagraphGap, double BaselineTolerance);
public sealed record NormalizedPage(int PageNumber, IReadOnlyList<TextLine> Lines);
public sealed record TextLine(int PageNumber, int Column, double Baseline, double Left,
    IReadOnlyList<StyledRun> Runs);
public sealed record StyledRun(string Text, string FontFamily, double FontSize, bool Bold, bool Italic);

// Step 4: section 5.
public interface IStatBlockSegmenter
{
    Segmentation Segment(IReadOnlyList<NormalizedPage> pages, NamedExceptions exceptions);
}
public sealed record Segmentation(IReadOnlyList<RawStatBlock> StatBlocks, IReadOnlyList<RawVariant> Variants,
    IReadOnlyList<DeferredItem> Deferred, IReadOnlyList<GroupHeading> Groups);
public sealed record RawStatBlock(string Name, PageRange Pages, GroupHeading? Group,
    IReadOnlyList<TextLine> TypeLine, IReadOnlyList<RawField> Fields,
    IReadOnlyList<RawPart> Parts, IReadOnlyList<TextLine> Description);
public sealed record RawVariant(string Heading, PageRange Pages, string ParentName, IReadOnlyList<TextLine> Body);
public sealed record RawField(string Label, IReadOnlyList<TextLine> Lines);
public sealed record RawPart(MonsterPartKind Kind, string PrintedName, IReadOnlyList<TextLine> Body);
public sealed record DeferredItem(string PrintedName, PageRange Pages, EntryType DeferredType);
public sealed record GroupHeading(string PrintedName, string Slug, string? ParentGroupSlug);
public sealed record NamedExceptions(IReadOnlyList<GroupException> Groups, IReadOnlyList<VariantException> Variants);
public sealed record GroupException(string StatBlockName, string? GroupSlug, int Page);  // null: stands alone
public sealed record VariantException(string VariantHeading, string ParentName, int Page);

// Step 5: section 6. Each reader returns the value plus the printed text, or an unparsed item.
public interface IMonsterBodyReader
{
    ReadResult<MonsterBody> Read(RawStatBlock block);
    ReadResult<MonsterBody> ReadVariant(RawVariant variant);
}
public interface IFieldReader<T>
{
    ReadResult<T> Read(RawField field, FieldContext context);
}
// One implementation each: TypeLineReader, ArmorClassReader, HitPointsReader, SpeedReader,
// AbilityScoresReader, SavingThrowsReader, SkillsReader, DamageModifierReader,
// ConditionImmunitiesReader, SensesReader, LanguagesReader, ChallengeReader.
public interface IUsageReader
{
    UsageReading ReadFromName(string printedName);   // splits name, usage and cost (N18)
}
public sealed record UsageReading(string Name, Usage? Usage, int? Cost);
public interface ISpellcastingReader
{
    ReadResult<Spellcasting> Read(RawPart trait);
}
public sealed record FieldContext(string EntryName, PageRange Pages);
public sealed record ReadResult<T>(T? Value, IReadOnlyList<UnparsedItem> Unparsed, IReadOnlyList<ParseError> Errors);
public sealed record UnparsedItem(string EntryName, string Location, int Page, string PrintedText);
public sealed record ParseError(string EntryName, string Location, int Page, string PrintedText, string Message);

// Step 6: section 7.
public interface IMentionLinker
{
    LinkedText Link(string storedText, IReadOnlyList<StyledRun> runs, LinkContext context);
}
public sealed record LinkContext(LibraryId Entry, string Location, IReadOnlySet<string> SelfNames);
public sealed record LinkedText(TextBlock Text, IReadOnlyList<FormVariantMatch> FormVariants);
public sealed record FormVariantMatch(LibraryId Entry, int Page, string Printed, string EntryName);
public interface INameIndex   // the set's own names, the vocabulary file and the not-in-SRD names
{
    IReadOnlyList<NameCandidate> Find(string foldedName);
}
public sealed record NameCandidate(LinkKind Kind, string Name, LinkTarget Target);
public interface ILinkDecisions
{
    LinkDecision? Find(LibraryId entry, string location, string printedWords, int occurrence);
    IReadOnlyList<LinkDecision> Unmatched { get; }
}
public sealed record LinkDecision(LibraryId Entry, string Location, string PrintedWords, int Occurrence,
    LinkTarget? Target, int Page, string Reason);   // Target null: stays text

// Data files (read once per run).
public interface IParserDataFiles
{
    Vocabulary ReadVocabulary(string path);
    ILinkDecisions ReadLinkDecisions(string path);
    NamedExceptions ReadNamedExceptions(string path);
    ExpectedLists ReadExpectedLists(string unparsedPath, string warningsPath);
}
public sealed record Vocabulary(IReadOnlyList<VocabularyName> Names, IReadOnlyList<VocabularyName> NotInSrd,
    IReadOnlyDictionary<string, string> EquipmentNameMap);
public sealed record VocabularyName(LinkKind Kind, string Name, int Page);
public sealed record ExpectedLists(IReadOnlyList<UnparsedItem> Unparsed, IReadOnlyList<ExpectedWarning> Warnings);
public sealed record ExpectedWarning(LibraryId Entry, string Field, string PrintedValue, int Page);

// Step 9: section 8.
public interface IExtractionReportWriter
{
    ExtractionReport Build(Segmentation segmentation, IReadOnlyList<LibraryEntry> entries,
        ExtractionDiagnostics diagnostics, ExpectedLists expected);
    void Write(ExtractionReport report, string jsonPath, string markdownPath);
}
public sealed record ExtractionDiagnostics(IReadOnlyList<UnparsedItem> Unparsed,
    IReadOnlyList<FormVariantMatch> FormVariants, IReadOnlyList<LinkDecision> DecisionsApplied);
public sealed record ExtractionReport(/* the 11 sections of section 8 */);

// The two commands.
public interface ISrdParserRunner
{
    RunResult Extract(ParserPaths paths);   // writes the set and report in place
    RunResult Verify(ParserPaths paths);    // writes to a temporary folder and compares bytes
}
public sealed record ParserPaths(string RepoRoot);
public sealed record RunResult(bool Succeeded, IReadOnlyList<string> Messages);
```

The writer of `srd/monster.json` is Core's library file writer with the fixed formatting of the library schema spec, and validation is Core's `ILibraryFileValidator`, so the parser has no serializer of its own.

## 10. Automated checks

Each check is written before or with the code it guards; tests and their expected files are guard files that the task building the parser can't edit unless the task says so. Expected values for golden cases come from the printed page, supplied by the SRD project with their pages, and are committed before any parser code, so each golden test fails first. Expected values are never copied from parser output.

| Check | What it proves | Requirements | Enforcement map row |
| --- | --- | --- | --- |
| `verify` in CI on all three systems | The committed set and report regenerate byte for byte from the pinned PDF | R1, R10, R11 | SRD set is reproducible |
| PDF pin test | A PDF whose SHA-256 differs from the pinned value stops the run with the exact message, before any page is read | R1 | SRD set is reproducible |
| Determinism tests | Sorting and formatting are culture-invariant (the run is repeated under two cultures and must match) and nothing depends on collection order | R10 | SRD set is reproducible |
| Normalization unit tests, one per rule N1–N19 | Each rule turns a small glyph fixture, built from its SRD 5.1 page, into the expected stored text | R3, R4 | Link spans valid (validation at the boundary) |
| Span lint (library schema spec V-SPN-1 to 3, V-TXT-1, -2) | Spans stay in range, don't overlap and cover a name or allowed form; text is NFC and in the Basic Multilingual Plane | R4, R7 | Link spans valid (validation at the boundary) |
| Slug unit tests | The slug rule on the recorded cases: Succubus/Incubus to succubus-incubus and Will-o’-Wisp to will-o-wisp (SRD 5.1 pp.349, 355), ×, +, the minus sign | R8 | Slug rule is frozen |
| Golden SRD ID snapshot | Every entry and part ID matches the committed snapshot | R8 | Slug rule is frozen |
| No unresolved monster links | No pending link of kind monster names a monster the set holds, and every group set's group has members | R7 | Library links resolve (validation at the boundary) |
| Name folding tests (Core) | NameFolding treats apostrophe, hyphen, case and space forms as equal and nothing else; LibraryImport resolves only on exactly one match | R7 | Library links resolve (validation at the boundary) |
| Link-decisions file check | Every row matches exactly one mention; an unmatched row fails the run | R13 | Library links resolve (validation at the boundary) |
| Self-validation before writing | A file failing the JSON Schema or a parser-checked V-rule is never written | R9 | Validation at the boundary |
| Unparsed gate | A new unparsed wording, not on `expected-unparsed.json`, fails `verify` | R12 | Validation at the boundary |
| Required-field failures | A stat block missing a required field stops the run with its name, page and printed line | R6 | Validation at the boundary |
| Attribution field | `srd/monster.json` carries Core's attribution constant word for word | R9 | SRD attribution present |
| Lair empty | No SRD entry has `lair` | R5 | Validation at the boundary |
| Accepted version check | CI and LibraryImport refuse an SRD set whose computed library version differs from `srd/accepted-version.txt` | R14 | New row: SRD set accepted before import |
| Leak check over the parser's data files | The vocabulary, link-decisions and named-exceptions files hold only names SRD 5.1 prints | R13 | Private data stays private |
| Golden cases (below) | Each recorded wording parses to the expected stored value | R5–R7 | New row: SRD parser golden cases |
| Creature-rules lint against `expected-warnings.json` | A lint warning not on the list fails the SRD-only build | — | Gap: arrives with the 2014 ruleset project |

**Golden cases.** Each is a committed expected fragment of `srd/monster.json`, compared exactly:

1. The four lycanthropes that print a form speed: the Werebear (SRD 5.1 p.326), Wereboar (p.327), Weretiger and Werewolf (p.328). Each speed line parses to its walking speed plus modes that carry the form condition, as in "30 ft. (40 ft. in wolf form)"; the Werebear's "30 ft. (40 ft., climb 30 ft. in bear or hybrid form)" gives two conditioned modes, walk 40 and climb 30. One test per lycanthrope, plus one that the Wererat's plain "30 ft." has no condition (p.327).
2. The goblin as a whole entry, matching the library schema spec's worked example (SRD 5.1 p.315).
3. The six monsters with spell slots and the six spellcasting NPCs, slots stored as printed, including the mummy lord's and the acolyte's (SRD 5.1 pp.334, 395).
4. The efreeti's shared pool, "3/day: enlarge/reduce, tongues" (SRD 5.1 p.310).
5. The frog: CR 0, 0 XP and no Actions section (SRD 5.1 p.372).
6. A metallic dragon's breath options with `parentPart` and the androsphinx's roars (SRD 5.1 pp.291–303, 347–354).
7. Legendary options with the prefix and a printed cost, and a legendary count matching its introduction (SRD 5.1 p.261).
8. The archmage's spell-source resistance and stoneskin provenance (SRD 5.1 p.395).
9. The cloud giant's weighted alignment pair (SRD 5.1 p.312).
10. The ankheg's conditional Armor Class (SRD 5.1 p.264).
11. The rakshasa's qualified vulnerability (SRD 5.1 p.341) and a devil's silvered resistance (SRD 5.1 p.274).
12. The elk's untyped extra damage, kept in text (SRD 5.1 p.372).
13. A swarm's size, member size and type (SRD 5.1 pp.389–391).
14. Both variants and their parents, including the Insect Swarms exception (SRD 5.1 pp.378, 389–391).
15. The Half-Dragon Template deferred, and the half-red dragon veteran's template example (SRD 5.1 pp.320–321, 403).
16. The four named group exceptions (SRD 5.1 pp.303, 319, 346, 354).
17. The archmage's Armor Class, "12 (15 with mage armor)" (SRD 5.1 p.395).
18. The Werebear's Armor Class, a first value with a form condition (SRD 5.1 p.326).

## 11. Unverified items, open items and attribution

**Unverified** (check before use; the compiler and tests are the final word):

- **The PDF library.** PdfPig is the first candidate. Before it is added, the first parser build checks its license (Apache-2.0-compatible), its maintenance, and that it gives each glyph's Unicode value, font name, size and position, including glyphs from fonts the page renderer lacks. If it fails, the next candidate is checked the same way; only `IPdfGlyphSource` changes.
- **The JSON Schema validator** for draft 2020-12 (JsonSchema.Net first), as in the library schema spec, section 12.
- **System.Text.Json** polymorphic records with the `form` discriminator and kebab-case enum names.
- **The PDF itself:** its file name, size (whether a plain Git file is reasonable) and SHA-256 are recorded when it is committed.
- **Run time.** The whole run is expected to take seconds, which is why `verify` runs on every pull request on all three systems; to be measured in the first build.

**Open items** (items 1, 2 and 5 are settled; 3 and 4 are filled before or during the first parser build):

1. **Dragon sub-groups.** A member's `group` holds the innermost heading it is printed under (section 5). Settled by the owner, 2026-12-04.
2. **Accepted version file.** `srd/accepted-version.txt` and its check (section 8) enforce "loads only after it passes". Settled by the owner, 2026-12-04.
3. **Values from the SRD project (supplied 2026-12-04, held in the SRD project and handed to the first parser build as data files):** the vocabulary file's names and pages; the golden cases' expected values; the printed saving-throw abbreviations; every printed Armor Class form with a condition; the full damage-defense wording table; the lycanthropes' speed lines (now in section 10); the six monsters with slots and six spellcasting NPCs; and the SRD 5.1 chapter titles for pp.261–357, 366–394 and 395–403, for the report's labels.
4. **Constants G, T and B** are placeholders, set from the first extraction and then frozen in the contract.
5. **Core additions:** `Slug`, `NameFolding` and a library file writer with the fixed formatting join Core's library records.

**Attribution.** The parser reads the System Reference Document 5.1, used under CC-BY-4.0; the PDF is committed under that license. Every public SRD file the parser writes carries SRD 5.1's attribution statement word for word in its `attribution` field, from the single constant in Core (SRD 5.1 p.1). Page citations here are to SRD 5.1 only.
