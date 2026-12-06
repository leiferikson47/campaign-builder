# Library schema spec — version 1 (envelope and monster body)

2026-12-03 · Zachary King

Approved by the owner on 2026-12-04; amended the same day before any commit (owner): a form condition on monster parts and on the first Armor Class value, from the SRD project's answers. This file is the public spec, committed as docs/specs/library-schema-v1.md. It cites SRD 5.1 pages only, and holds no private content.

## 1. Scope and requirements

Library schema version 1 defines the shared envelope every library entry has, the link shapes, and one entry body: the monster stat block. Rules are 2014 (5e) only. Spells, items, classes and every other body come in later schema versions. Terms: a *library entry* is one printed record (a stat block); a *JSON Schema* is a machine-readable description of what a valid JSON file looks like; a *link* is a stored pointer from one entry to another entry it names.

Requirements (numbered so plans, tests and reviews can cite them):

1. **R1.** Every library entry has the shared envelope: library ID, edition, entry type, printed name, set, source, printed pages, optional structural parent, and optional verbatim text.
2. **R2.** Library IDs follow `edition:type:source:name#part` and the frozen slug rule; entry type names come from a closed list of 21 (section 3).
3. **R3.** Version 1 has one body, `monster`, covering monsters, creatures and NPCs printed as stat blocks, and variants printed as sidebars with a parent stat block.
4. **R4.** A field or table cell that names an entry holds a link; prose keeps its verbatim text with link spans (start, length, targets).
5. **R5.** A link target is an entry (optionally with a #part), a closed set, or a pending link (printed name and expected kind). An allowed set is a list of links or a filter built from a closed list of fields.
6. **R6.** Everything a monster names whose type isn't in version 1 is a pending link; nothing is dropped.
7. **R7.** Link spans count UTF-16 code units in the stored text, which is Unicode NFC after the parser's documented normalization, with no characters outside the Basic Multilingual Plane.
8. **R8.** Numbers are stored as printed: the parsed value, with the printed form kept wherever parsing would lose it.
9. **R9.** The public schema is JSON Schema draft 2020-12 with closed objects, falling back to draft-07 only if no suitable .NET validator supports 2020-12.
10. **R10.** Every library file is validated twice: by the parser before it writes, and by LibraryImport before anything enters library.db. Any error stops the import and leaves library.db unchanged.
11. **R11.** library.db is rebuilt from the library files; it has an entries table, a links table and a meta table, and no migrations.
12. **R12.** The library version string is the edition, the schema version and the first 12 hex characters of a SHA-256 over the imported files, for example `5e14-s1-3fa9c2e81b07`.
13. **R13.** The public SRD set holds SRD 5.1 content only, with the SRD 5.1 attribution statement, and no book ID, book code or book page.

## 2. Components and data flow

The library model (the C# records and the reader interface) lives in Core; the SRD parser and LibraryImport are tools that reference Core, so the JSON and the C# types can't drift apart. Arrows point from the user to what it depends on.

```mermaid
flowchart LR
  subgraph Public repo
    PDF[SRD 5.1 PDF\npinned by SHA-256]
    Parser[SRD parser\ntool, C#]
    Json[SRD set JSON\nsrd/monster.json]
    Schema[Library JSON Schema\nschemas/library/v1]
    Report[Public extraction report]
    Import[tools/LibraryImport]
    Core[Core\nCampaignBuilder.Core.Library]
    App[GmApp]
  end
  Db[(library.db\nread-only, rebuilt)]
  Parser --> PDF
  Parser --> Core
  Parser -->|writes| Json
  Parser -->|writes| Report
  Parser -->|self-validates against| Schema
  Import --> Core
  Import -->|validates against| Schema
  Import -->|reads| Json
  Import -->|builds| Db
  App --> Core
  Core -->|ILibraryReader reads| Db
```

Data flow, one import:

```mermaid
sequenceDiagram
  participant P as SRD parser
  participant V as Schema validator
  participant J as SRD set JSON (committed)
  participant I as LibraryImport
  participant D as library.db
  P->>P: read SRD 5.1 pages, normalize text, build entries
  P->>V: validate each output file
  V-->>P: errors stop the run, and nothing is written
  P->>J: write files (sorted, fixed formatting)
  I->>J: read every file
  I->>V: validate each file (size limits, schema)
  I->>I: cross-file checks: duplicate IDs, links, spans
  I->>D: write a new database to a temporary file
  I->>D: replace library.db only if every check passed
  I->>D: meta: schema version, library version, content hash
```

CI regenerates the SRD set JSON from the PDF and fails on any byte difference. The private comparison with expected counts happens outside the repo; a set loads into library.db only after it passes.

## 3. Shared envelope

Every entry is one JSON object: the envelope fields plus a `body` whose shape is chosen by `type`. Every object is closed (`additionalProperties: false` or `unevaluatedProperties: false`), so an unknown field is an error. Property names are camelCase.

**Entry types (permanent, singular, kebab-case; 21).** monster, spell, magic-item, equipment, class, race, background, feat, condition, plane, deity, trap, disease, poison, rule, language, skill, ability, creature-type, damage-type, template. Only `monster` has a body in version 1; the other names are fixed now because they appear in IDs and link kinds.

**Sub-entry IDs.** A sub-entry (a trait, action, reaction or legendary option) has a part string, and its ID is the entry ID plus `#part`. Parts are stored on the sub-entries themselves, wherever the body keeps them, and must be unique within the entry (V-ID-4). The envelope does not repeat them in a second list, so they're stored once.

Outline (`schemas/library/v1/envelope.schema.json`):

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "$id": "urn:campaign-builder:library:v1:envelope",
  "$defs": {
    "libraryId": {
      "type": "string",
      "pattern": "^(5e14|5e24):(monster|spell|magic-item|equipment|class|race|background|feat|condition|plane|deity|trap|disease|poison|rule|language|skill|ability|creature-type|damage-type|template):[a-z0-9]+(-[a-z0-9]+)*:[a-z0-9]+(-[a-z0-9]+)*(#[a-z0-9]+(-[a-z0-9]+)*)?$"
    },
    "part": { "type": "string", "pattern": "^[a-z0-9]+(-[a-z0-9]+)*$" },
    "entryType": { "enum": ["monster", "spell", "magic-item", "equipment", "class", "race", "background", "feat", "condition", "plane", "deity", "trap", "disease", "poison", "rule", "language", "skill", "ability", "creature-type", "damage-type", "template"] },
    "pageRange": {
      "type": "object",
      "required": ["start", "end"],
      "properties": { "start": { "type": "integer", "minimum": 1 }, "end": { "type": "integer", "minimum": 1 } },
      "additionalProperties": false
    },
    "structuralParent": {
      "type": "object",
      "required": ["role", "target"],
      "properties": {
        "role": { "enum": ["variant-of"] },
        "target": { "$ref": "links.schema.json#/$defs/linkTarget" }
      },
      "additionalProperties": false
    },
    "entry": {
      "type": "object",
      "required": ["id", "edition", "type", "name", "set", "source", "pages", "body"],
      "properties": {
        "id": { "$ref": "#/$defs/libraryId" },
        "edition": { "enum": ["5e14", "5e24"] },
        "type": { "$ref": "#/$defs/entryType" },
        "name": { "type": "string", "minLength": 1 },
        "set": { "enum": ["srd", "book"] },
        "source": { "type": "string", "pattern": "^[a-z0-9]+$" },
        "pages": { "$ref": "#/$defs/pageRange" },
        "parent": { "$ref": "#/$defs/structuralParent" },
        "text": { "$ref": "links.schema.json#/$defs/textBlock" },
        "body": { "type": "object" }
      },
      "allOf": [
        { "if": { "properties": { "type": { "const": "monster" } } },
          "then": { "properties": { "body": { "$ref": "monster.schema.json" } } } },
        { "if": { "properties": { "type": { "not": { "const": "monster" } } } },
          "then": false }
      ],
      "unevaluatedProperties": false
    }
  }
}
```

Field notes:

- **id**: the permanent library ID. Its edition, type and source segments must equal the envelope's `edition`, `type` and `source` (V-ID-2). It never holds a `#part`.
- **name**: the printed heading name after normalization, for display. The ID's name segment comes from it through the slug rule; the schema checks the ID's shape, and the golden ID snapshot checks the slugs (section 11).
- **set** and **source**: `srd` entries always have source `srd51` (V-SET-1). The pattern lets a private set use its own short code without the public schema naming one.
- **pages**: printed SRD 5.1 pages; `start` equals `end` for a one-page stat block.
- **parent**: a structural link (not counted as a mention). In version 1 its only role is `variant-of`, for a variant's parent stat block.
- **text**: the entry's own prose. For a monster this is its description paragraphs, where SRD 5.1 prints one after the stat block (for example SRD 5.1 pp.366–381).
- The second `if` makes every type except `monster` invalid in version 1, so a file can't carry an entry the app can't read.

## 4. Library links

A library link points from one entry to another entry it names, inside one edition's library, and carries no library version. There are three places a link can sit: a **field** (such as a monster's creature type), a **link span** over a name in verbatim text, or a **structural** field (a variant's parent, a sub-entry's parent part, a group), which is not counted as a mention.

**Link targets.** Every link holds one of three forms, told apart by its `form` property:

- `entry`: a resolved library ID, optionally with a `#part` (`5e14:monster:srd51:goblin#scimitar`).
- `closed-set`: a fixed group of entries the text means all at once. A closed set is stored as its definition, never expanded: an explicit list of IDs; every entry of one kind, minus listed exceptions ("Languages all"); or every monster in one group (a group-name plural). It is expanded when library.db is read, so it stays correct when more entries arrive.
- `pending`: the printed name and the expected kind only. It resolves in LibraryImport when library.db is built; the JSON keeps the pending record, so a rebuild without the matching entries returns it to pending. Campaign references never point at a pending link.

**Allowed sets.** A choice the GM or a player makes (a shape-change form, a language choice, "(any race)") is an allowed set on the library entry; the pick is stored on the instance and checked against it. An allowed set is a `list` of link targets, or a `filter`. A filter names a kind and may add terms from a closed list; it is not a query language. In version 1, monster filters may use creature type, a CR minimum and maximum, sizes and exceptions; every other kind may use exceptions only (an open language choice is a filter of kind `language` with no terms). Later terms (spell level, damage type, category, movement, property) arrive with their bodies.

**Link kinds.** A link's expected kind uses the 21 entry type names (section 3) plus `place`, which exists only for pending links. A pending link to something inside an entry adds a part kind: `class-feature`, `subclass`, `racial-trait` or `subrace`. A creature is kind `monster`.

**Link spans.** A span covers one name in a text block: `start` and `length` in UTF-16 code units of the stored text, and one or two link targets (two when one printed name means two things, such as a magic item and its base), or an allowed set as `choice`. Spans are regenerated on every extraction and never hand-edited; they don't overlap, and each covers the target's name or an allowed mention form (a plural, a case variant, or a different hyphen, space or apostrophe form).

Outline (`schemas/library/v1/links.schema.json`, abridged):

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "$id": "urn:campaign-builder:library:v1:links",
  "$defs": {
    "linkKind": { "enum": ["monster", "spell", "magic-item", "equipment", "class", "race", "background", "feat", "condition", "plane", "deity", "trap", "disease", "poison", "rule", "language", "skill", "ability", "creature-type", "damage-type", "template", "place"] },
    "partKind": { "enum": ["class-feature", "subclass", "racial-trait", "subrace"] },
    "linkTarget": { "oneOf": [
      { "type": "object", "required": ["form", "id"], "additionalProperties": false,
        "properties": { "form": { "const": "entry" }, "id": { "$ref": "envelope.schema.json#/$defs/libraryId" } } },
      { "$ref": "#/$defs/closedSet" },
      { "type": "object", "required": ["form", "printedName", "kind"], "additionalProperties": false,
        "properties": { "form": { "const": "pending" }, "printedName": { "type": "string", "minLength": 1 },
          "kind": { "$ref": "#/$defs/linkKind" }, "partKind": { "$ref": "#/$defs/partKind" } } }
    ] },
    "closedSet": { "type": "object", "required": ["form"], "additionalProperties": false,
      "properties": {
        "form": { "const": "closed-set" },
        "members": { "type": "array", "minItems": 2, "items": { "$ref": "envelope.schema.json#/$defs/libraryId" } },
        "allOfKind": { "$ref": "#/$defs/linkKind" },
        "except": { "type": "array", "items": { "$ref": "#/$defs/linkTarget" } },
        "group": { "$ref": "envelope.schema.json#/$defs/part" } },
      "oneOf": [ { "required": ["members"] }, { "required": ["allOfKind"] }, { "required": ["group"] } ] },
    "allowedSet": { "oneOf": [
      { "type": "object", "required": ["form", "members"], "additionalProperties": false,
        "properties": { "form": { "const": "list" }, "members": { "type": "array", "minItems": 2, "items": { "$ref": "#/$defs/linkTarget" } } } },
      { "type": "object", "required": ["form", "kind"], "additionalProperties": false,
        "properties": { "form": { "const": "filter" }, "kind": { "$ref": "#/$defs/linkKind" },
          "creatureType": { "$ref": "#/$defs/linkTarget" },
          "crMin": { "$ref": "monster.schema.json#/$defs/challengeRating" },
          "crMax": { "$ref": "monster.schema.json#/$defs/challengeRating" },
          "sizes": { "type": "array", "items": { "$ref": "monster.schema.json#/$defs/size" } },
          "except": { "type": "array", "items": { "$ref": "#/$defs/linkTarget" } } } }
    ] },
    "linkSpan": { "type": "object", "required": ["start", "length"], "additionalProperties": false,
      "properties": { "start": { "type": "integer", "minimum": 0 }, "length": { "type": "integer", "minimum": 1 },
        "links": { "type": "array", "minItems": 1, "maxItems": 2, "items": { "$ref": "#/$defs/linkTarget" } },
        "choice": { "$ref": "#/$defs/allowedSet" } },
      "anyOf": [ { "required": ["links"] }, { "required": ["choice"] } ] },
    "textBlock": { "type": "object", "required": ["text", "spans"], "additionalProperties": false,
      "properties": { "text": { "type": "string" }, "spans": { "type": "array", "items": { "$ref": "#/$defs/linkSpan" } } } }
  }
}
```

Rules the schema can't express, such as span ranges and the filter-term limits per kind, are validation rules in section 7.

## 5. Monster body

The monster body holds one stat block as SRD 5.1 prints it (stat block fields: SRD 5.1 pp.254–260). It parses what later modules need to compute or filter on, keeps the printed form wherever parsing would lose it, and leaves everything else as verbatim text with link spans. **The printed lists below were supplied from SRD 5.1 pages on 2026-12-04 (SRD answers for the library schema spec, recorded in the design doc**).

| Field | Holds | Notes |
| --- | --- | --- |
| entryKind | `stat-block` or `variant` | A variant (SRD 5.1 p.378, pp.389–391) needs `parent` with role `variant-of` and holds only the fields it prints |
| group | printed name and slug | Group heading the block is printed under; not an entry. Named exceptions are set by the parser |
| size | Tiny, Small, Medium, Large, Huge or Gargantuan (SRD 5.1 p.254) | Plus `swarm` with `memberSize` for a swarm of smaller creatures (SRD 5.1 pp.389–391) |
| creatureType | link, kind `creature-type` | Pending in version 1 |
| typeTags | list of strings | Category values, not links |
| raceChoice | allowed set, kind `race` | Only for the NPC type tag "(any race)" |
| alignment | one of the ten printed values (lawful good, neutral good, chaotic good, lawful neutral, neutral, chaotic neutral, lawful evil, neutral evil, chaotic evil, unaligned; SRD 5.1 p.255) or null; printed text; optional weighted values | Placeholders ("any alignment", "any non-good alignment", "any non-lawful alignment", "any evil alignment", "any chaotic alignment") store null with the printed text. A weighted pair, "neutral good (50%) or neutral evil (50%)" (SRD 5.1 p.312), stores null plus each value with its percent (owner, 2026-12-04). No link |
| armorClass | list of value, printed source text, optional condition text | First item is the default; armor and spell names in the source are spans (SRD 5.1 p.264). The first item may carry a form condition, as in "10 in humanoid form, 11 (natural armor) in bear and hybrid form" (SRD 5.1 pp.326–328); a spell-conditioned value such as "12 (15 with mage armor)" is a second item whose condition names the spell (pp.395, 398, 400) |
| hitPoints | average and dice, as printed | Both stored; never recomputed |
| speed | list of mode, feet, optional hover flag, optional form condition; printed text | Modes are game terms, not links. "(hover)" follows a fly speed (SRD 5.1 p.264). A form condition holds a speed that applies only in a named form, like an AC condition (SRD 5.1 pp.326–328). "0 ft." is a valid walking speed (SRD 5.1 p.256) |
| abilityScores | six of: ability ID, score, printed modifier | Keyed by fixed ability IDs |
| savingThrows | list of ability ID and bonus | Plain values, not links |
| skills | list of skill link, bonus, optional condition text | Skill links pending in version 1 |
| damageVulnerabilities, damageResistances, damageImmunities | list of damage modifiers | See below |
| conditionImmunities | list of links, kind `condition` | Pending in version 1 |
| senses | text block, passive Perception value | "passive Perception" is a span to the Perception skill |
| languages | text block, links, optional closed set, optional choice, understands-only flag, telepathy feet | "—" stores an empty list |
| challenge | rating, one of the 34 printed values: 0, 1/8, 1/4, 1/2 and 1 to 30 (SRD 5.1 p.258); XP as an integer | A CR 0 creature can print 0 XP (SRD 5.1 pp.258, 372) |
| traits, actions, reactions, legendaryActions | lists of monster parts | Any may be absent; a block with no Actions section is valid (SRD 5.1 p.372) |
| legendaryIntro | text block, legendary action count | Required when a block has legendary options. The count is parsed from "can take N legendary actions", which every SRD 5.1 legendary block prints (SRD 5.1 p.261) |
| templateExample | template link and base link | Only on a template's printed example (SRD 5.1 pp.320–321, 403); template link pending in version 1 |

**Damage modifier.** `damageTypes`: damage-type links (pending in version 1). `bypassedBy`: attack properties that bypass it, from `magical`, `silvered`, `adamantine` (SRD 5.1 pp.274, 354–356). `qualifierText`: printed text for a qualifier the app can't evaluate, such as one that depends on the attacker (SRD 5.1 p.341). `printed`: the whole printed item as a text block. damageSource: spell, for "damage from spells", which names no damage type, so damageTypes may then be empty (SRD 5.1 p.395). provenance: printed text naming the effect that grants the defense, with a span to the spell, such as "(from stoneskin)" (SRD 5.1 pp.395–396); the first build doesn't automate it. The parser reads the singular label "Damage Resistance" as Damage Resistances, and maps each printed silvered and adamantine wording to the same bypass data.

**Monster part.** One trait, action, reaction or legendary option: `part` (the sub-entry part string), `name` (printed), `partKind` (`trait`, `action`, `reaction`, `legendary-action`), optional `parentPart`, optional `usage`, optional `weapon` (an equipment link for an attack named for a weapon), optional `spellcasting`, optional `formCondition`, and `text`. A form note printed in a part's name, such as "(Humanoid or Hybrid Form Only)" or "(Hag Form Only)", is removed from the name and stored in `formCondition` as text, as a speed carries a form condition (SRD 5.1 pp.273, 278, 320, 327–329, 333, 337, 349, 353). A part's name is its printed name without a usage or cost parenthetical; that goes into usage or cost. A legendary option printed with "(Costs 2 Actions)" or "(Costs 3 Actions)" has cost 2 or 3, and no cost means 1 (SRD 5.1 p.261). Legendary options always take a `legendary-` prefix (`#legendary-tail-attack`). Options that share one usage (breath-weapon options, SRD 5.1 pp.291–303) are flat parts whose `parentPart` names the part holding the usage.

**Usage.** `kind`: `at-will`, `per-day`, `recharge`, `rest`, `per-turn`, `slots`; `count`; `each` (true when "each" is printed); `rechargeMin` and `rechargeMax` ("Recharge 5–6"); `rest` (short-or-long, the only rest notation SRD 5.1 stat blocks print, as "(Recharges after a Short or Long Rest)"; the rules on p.259 spell it "Recharge after a Short or Long Rest", and both map to the same value); `slotLevel`; and `printed`, the notation exactly as stored. "1/Turn" is `per-turn` with its printed form kept.

**Spellcasting.** On a spellcasting trait: optional `class` (a class link, for an NPC whose trait names one) and `pools`, each with a `usage`, a `shared` flag and spell links. A per-day line naming several spells without "each" is one shared pool (SRD 5.1 p.310). Slots are stored as printed, even where they differ from a class table (SRD 5.1 pp.334, 395). Every spell link in a pool also has a span over the same name in the trait's text (V-LNK-6).

**Lair.** Optional `lair`, holding intro text and two part lists, lair actions and regional effects (part kinds `lair-action` and `regional-effect`). No SRD 5.1 stat block prints either; the only lair text is the rules on SRD 5.1 p.260. So `lair` is always absent in the SRD set, and a test checks that. The fields exist so a private set can fill them without a schema change.

Outline (`schemas/library/v1/monster.schema.json`, abridged):

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "$id": "urn:campaign-builder:library:v1:monster",
  "type": "object",
  "required": ["entryKind"],
  "additionalProperties": false,
  "properties": {
    "entryKind": { "enum": ["stat-block", "variant"] },
    "group": { "type": "object", "required": ["printedName", "slug"], "additionalProperties": false,
      "properties": { "printedName": { "type": "string" }, "slug": { "$ref": "envelope.schema.json#/$defs/part" } } },
    "size": { "$ref": "#/$defs/size" },
    "swarm": { "type": "object", "required": ["memberSize"], "additionalProperties": false,
      "properties": { "memberSize": { "$ref": "#/$defs/size" } } },
    "creatureType": { "$ref": "links.schema.json#/$defs/linkTarget" },
    "typeTags": { "type": "array", "items": { "type": "string" } },
    "raceChoice": { "$ref": "links.schema.json#/$defs/allowedSet" },
    "alignment": { "type": "object", "required": ["printed"], "additionalProperties": false,
      "properties": { "value": { "$ref": "#/$defs/alignmentValue" }, "printed": { "type": "string" },
        "weighted": { "type": "array", "minItems": 2, "items": { "type": "object", "required": ["value", "percent"], "additionalProperties": false,
          "properties": { "value": { "$ref": "#/$defs/alignmentValue" }, "percent": { "type": "integer", "minimum": 1, "maximum": 100 } } } } } },
    "armorClass": { "type": "array", "minItems": 1, "items": { "type": "object", "required": ["value"], "additionalProperties": false,
      "properties": { "value": { "type": "integer" }, "source": { "$ref": "links.schema.json#/$defs/textBlock" },
        "condition": { "$ref": "links.schema.json#/$defs/textBlock" } } } },
    "hitPoints": { "type": "object", "required": ["average"], "additionalProperties": false,
      "properties": { "average": { "type": "integer", "minimum": 0 }, "dice": { "type": "string" } } },
    "speed": { "type": "object", "required": ["printed", "modes"], "additionalProperties": false,
      "properties": { "printed": { "type": "string" }, "modes": { "type": "array", "items": { "type": "object",
        "required": ["mode", "feet"], "additionalProperties": false,
        "properties": { "mode": { "type": "string" }, "feet": { "type": "integer", "minimum": 0 }, "hover": { "type": "boolean" }, "condition": { "$ref": "links.schema.json#/$defs/textBlock" } } } } } },
    "abilityScores": { "type": "array", "minItems": 6, "maxItems": 6, "items": { "type": "object",
      "required": ["ability", "score", "modifier"], "additionalProperties": false,
      "properties": { "ability": { "$ref": "envelope.schema.json#/$defs/libraryId" }, "score": { "type": "integer" }, "modifier": { "type": "integer" } } } },
    "savingThrows": { "type": "array", "items": { "$ref": "#/$defs/abilityBonus" } },
    "skills": { "type": "array", "items": { "$ref": "#/$defs/skillBonus" } },
    "damageVulnerabilities": { "type": "array", "items": { "$ref": "#/$defs/damageModifier" } },
    "damageResistances": { "type": "array", "items": { "$ref": "#/$defs/damageModifier" } },
    "damageImmunities": { "type": "array", "items": { "$ref": "#/$defs/damageModifier" } },
    "conditionImmunities": { "type": "array", "items": { "$ref": "links.schema.json#/$defs/linkTarget" } },
    "senses": { "$ref": "#/$defs/senses" },
    "languages": { "$ref": "#/$defs/languages" },
    "challenge": { "type": "object", "required": ["rating", "xp"], "additionalProperties": false,
      "properties": { "rating": { "$ref": "#/$defs/challengeRating" }, "xp": { "type": "integer", "minimum": 0 } } },
    "traits": { "$ref": "#/$defs/parts" },
    "actions": { "$ref": "#/$defs/parts" },
    "reactions": { "$ref": "#/$defs/parts" },
    "legendaryIntro": { "type": "object", "required": ["text", "count"], "additionalProperties": false,
      "properties": { "text": { "$ref": "links.schema.json#/$defs/textBlock" }, "count": { "type": "integer", "minimum": 1 } } },
    "legendaryActions": { "$ref": "#/$defs/parts" },
    "lair": { "type": "object", "additionalProperties": false,
      "properties": { "intro": { "$ref": "links.schema.json#/$defs/textBlock" },
        "lairActions": { "$ref": "#/$defs/parts" }, "regionalEffects": { "$ref": "#/$defs/parts" } } },
    "templateExample": { "type": "object", "required": ["template", "base"], "additionalProperties": false,
      "properties": { "template": { "$ref": "links.schema.json#/$defs/linkTarget" }, "base": { "$ref": "links.schema.json#/$defs/linkTarget" } } }
  },
  "$defs": {
    "size": { "enum": ["Tiny", "Small", "Medium", "Large", "Huge", "Gargantuan"] },
    "alignmentValue": { "enum": ["lawful good", "neutral good", "chaotic good", "lawful neutral", "neutral", "chaotic neutral", "lawful evil", "neutral evil", "chaotic evil", "unaligned"] },
    "challengeRating": { "enum": ["0", "1/8", "1/4", "1/2", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12", "13", "14", "15", "16", "17", "18", "19", "20", "21", "22", "23", "24", "25", "26", "27", "28", "29", "30"] },
    "restKind": { "enum": ["short-or-long"] },
    "usage": { "type": "object", "required": ["kind", "printed"], "additionalProperties": false,
      "properties": { "kind": { "enum": ["at-will", "per-day", "recharge", "rest", "per-turn", "slots"] },
        "count": { "type": "integer", "minimum": 1 }, "each": { "type": "boolean" },
        "rechargeMin": { "type": "integer" }, "rechargeMax": { "type": "integer" },
        "rest": { "$ref": "#/$defs/restKind" }, "slotLevel": { "type": "integer", "minimum": 1 },
        "printed": { "type": "string" } } },
    "part": { "type": "object", "required": ["part", "name", "partKind", "text"], "additionalProperties": false,
      "properties": { "part": { "$ref": "envelope.schema.json#/$defs/part" }, "name": { "type": "string" },
        "partKind": { "enum": ["trait", "action", "reaction", "legendary-action", "lair-action", "regional-effect"] },
        "cost": { "type": "integer", "minimum": 2 },
        "parentPart": { "$ref": "envelope.schema.json#/$defs/part" },
        "usage": { "$ref": "#/$defs/usage" },
        "weapon": { "$ref": "links.schema.json#/$defs/linkTarget" },
        "spellcasting": { "$ref": "#/$defs/spellcasting" },
        "formCondition": { "$ref": "links.schema.json#/$defs/textBlock" },
        "text": { "$ref": "links.schema.json#/$defs/textBlock" } } },
    "parts": { "type": "array", "items": { "$ref": "#/$defs/part" } },
    "spellcasting": { "type": "object", "required": ["pools"], "additionalProperties": false,
      "properties": { "class": { "$ref": "links.schema.json#/$defs/linkTarget" },
        "pools": { "type": "array", "minItems": 1, "items": { "type": "object",
          "required": ["usage", "shared", "spells"], "additionalProperties": false,
          "properties": { "usage": { "$ref": "#/$defs/usage" }, "shared": { "type": "boolean" },
            "spells": { "type": "array", "minItems": 1, "items": { "$ref": "links.schema.json#/$defs/linkTarget" } } } } } } },
    "abilityBonus": { "type": "object", "required": ["ability", "bonus"], "additionalProperties": false,
      "properties": { "ability": { "$ref": "envelope.schema.json#/$defs/libraryId" }, "bonus": { "type": "integer" } } },
    "skillBonus": { "type": "object", "required": ["skill", "bonus"], "additionalProperties": false,
      "properties": { "skill": { "$ref": "links.schema.json#/$defs/linkTarget" }, "bonus": { "type": "integer" },
        "condition": { "$ref": "links.schema.json#/$defs/textBlock" } } },
    "damageModifier": { "type": "object", "required": ["damageTypes", "printed"], "additionalProperties": false,
      "properties": { "damageTypes": { "type": "array", "items": { "$ref": "links.schema.json#/$defs/linkTarget" } },
        "bypassedBy": { "type": "array", "uniqueItems": true, "items": { "enum": ["magical", "silvered", "adamantine"] } },
        "qualifierText": { "type": "string" },
        "damageSource": { "enum": ["spell"] },
        "provenance": { "$ref": "links.schema.json#/$defs/textBlock" },
        "printed": { "$ref": "links.schema.json#/$defs/textBlock" } } },
    "senses": { "type": "object", "required": ["text", "passivePerception"], "additionalProperties": false,
      "properties": { "text": { "$ref": "links.schema.json#/$defs/textBlock" }, "passivePerception": { "type": "integer" } } },
    "languages": { "type": "object", "required": ["text", "links"], "additionalProperties": false,
      "properties": { "text": { "$ref": "links.schema.json#/$defs/textBlock" },
        "links": { "type": "array", "items": { "$ref": "links.schema.json#/$defs/linkTarget" } },
        "choice": { "$ref": "links.schema.json#/$defs/allowedSet" },
        "understandsOnly": { "type": "boolean" }, "telepathyFeet": { "type": "integer", "minimum": 0 } } }
  }
}
```

Required fields for `stat-block` (size, creatureType, alignment, armorClass, hitPoints, speed, abilityScores, challenge) are enforced by an `if`/`then` on `entryKind` in the full file; a `variant` requires only `entryKind` and the envelope's `parent`.

## 6. Files, library.db and C# signatures

**Library files.** One file per entry type per set, such as `srd/monster.json`. Each file has a small wrapper (`schemas/library/v1/file.schema.json`):

```json
{
  "$schema": "urn:campaign-builder:library:v1:file",
  "schemaVersion": 1,
  "edition": "5e14",
  "set": "srd",
  "type": "monster",
  "attribution": "<the SRD 5.1 attribution statement, from Core's constant>",
  "entries": [ ]
}
```

The writer's output is fixed so the same input always gives the same bytes: entries sorted by library ID (ordinal), properties in the schema's order, optional properties left out when empty, 2-space indent, UTF-8 without a byte-order mark, LF line endings and one final newline.

**library.db** (SQLite; read with Microsoft.Data.Sqlite and plain SQL):

| Table | Columns | Notes |
| --- | --- | --- |
| entries | id (primary key), type, name, set, page\_start, page\_end, body\_json | type, name, set and page\_start indexed; body\_json is the whole entry object |
| links | from\_id, from\_part, location, span\_start, span\_length, form, target\_kind, target\_id, printed\_name, target\_json | One row per link: field, span or structural. location is a JSON Pointer to the field. target\_id is null for a closed set, a choice or an unresolved pending link |
| meta | key (primary key), value | schema\_version, library\_version, content\_hash (full 64 hex characters) |

No search index (it comes with the library browser). Pending links resolve here: a pending link resolves when exactly one entry of the expected kind has the printed name under the parser's name-matching rules; zero or several matches leave it pending and listed in the import report.

**C# signatures** (design only, no implementations; namespace `CampaignBuilder.Core.Library`; JSON through System.Text.Json, camelCase):

```csharp
// Identity
public readonly record struct LibraryId
{
    public string Value { get; }
    public string Edition { get; }
    public EntryType Type { get; }
    public string Source { get; }
    public string Name { get; }
    public string? Part { get; }
    public static LibraryId Parse(string value);          // throws FormatException with V-ID-1's message
    public static bool TryParse(string value, out LibraryId id);
    public LibraryId WithoutPart();
    public LibraryId WithPart(string part);
}

public enum EntryType { Monster, Spell, MagicItem, Equipment, Class, Race, Background, Feat, Condition,
    Plane, Deity, Trap, Disease, Poison, Rule, Language, Skill, Ability, CreatureType, DamageType, Template }
public enum LinkKind { /* the 21 EntryType values */ Place }
public enum PartKind { ClassFeature, Subclass, RacialTrait, Subrace }
public enum EntrySet { Srd, Book }

// Envelope
public sealed record PageRange(int Start, int End);
public sealed record StructuralParent(ParentRole Role, LinkTarget Target);
public enum ParentRole { VariantOf }
public sealed record LibraryEntry(
    LibraryId Id, string Edition, EntryType Type, string Name, EntrySet Set, string Source,
    PageRange Pages, StructuralParent? Parent, TextBlock? Text, EntryBody Body);
public abstract record EntryBody;

// Links
public sealed record TextBlock(string Text, IReadOnlyList<LinkSpan> Spans);
public sealed record LinkSpan(int Start, int Length, IReadOnlyList<LinkTarget> Links, AllowedSet? Choice);
public abstract record LinkTarget;
public sealed record EntryLink(LibraryId Id) : LinkTarget;
public sealed record PendingLink(string PrintedName, LinkKind Kind, PartKind? PartKind) : LinkTarget;
public abstract record ClosedSet : LinkTarget;
public sealed record MemberSet(IReadOnlyList<LibraryId> Members) : ClosedSet;
public sealed record AllOfKindSet(LinkKind Kind, IReadOnlyList<LinkTarget> Except) : ClosedSet;
public sealed record GroupSet(string GroupSlug) : ClosedSet;
public abstract record AllowedSet;
public sealed record AllowedList(IReadOnlyList<LinkTarget> Members) : AllowedSet;
public sealed record AllowedFilter(LinkKind Kind, LinkTarget? CreatureType, string? CrMin, string? CrMax,
    IReadOnlyList<string> Sizes, IReadOnlyList<LinkTarget> Except) : AllowedSet;

// Monster body (records abridged; one property per schema field)
public sealed record MonsterBody(MonsterEntryKind EntryKind, MonsterGroup? Group, string? Size, Swarm? Swarm,
    LinkTarget? CreatureType, IReadOnlyList<string> TypeTags, AllowedSet? RaceChoice, Alignment? Alignment,
    IReadOnlyList<ArmorClass> ArmorClass, HitPoints? HitPoints, Speed? Speed,
    IReadOnlyList<AbilityScore> AbilityScores, IReadOnlyList<AbilityBonus> SavingThrows,
    IReadOnlyList<SkillBonus> Skills, IReadOnlyList<DamageModifier> DamageVulnerabilities,
    IReadOnlyList<DamageModifier> DamageResistances, IReadOnlyList<DamageModifier> DamageImmunities,
    IReadOnlyList<LinkTarget> ConditionImmunities, Senses? Senses, Languages? Languages, Challenge? Challenge,
    IReadOnlyList<MonsterPart> Traits, IReadOnlyList<MonsterPart> Actions, IReadOnlyList<MonsterPart> Reactions,
    LegendaryIntro? LegendaryIntro, IReadOnlyList<MonsterPart> LegendaryActions,
    Lair? Lair, TemplateExample? TemplateExample) : EntryBody;
public sealed record Lair(TextBlock? Intro, IReadOnlyList<MonsterPart> LairActions, IReadOnlyList<MonsterPart> RegionalEffects);
public sealed record SpeedMode(string Mode, int Feet, bool Hover, TextBlock? Condition);
public sealed record Alignment(string? Value, string Printed, IReadOnlyList<WeightedAlignment> Weighted);
public sealed record WeightedAlignment(string Value, int Percent);
public sealed record DamageModifier(IReadOnlyList<LinkTarget> DamageTypes, IReadOnlyList<AttackProperty> BypassedBy,
    string? QualifierText, DamageSource? DamageSource, TextBlock? Provenance, TextBlock Printed);
public enum AttackProperty { Magical, Silvered, Adamantine }
public enum DamageSource { Spell }
public enum MonsterPartKind { Trait, Action, Reaction, LegendaryAction, LairAction, RegionalEffect }
public sealed record MonsterPart(string Part, string Name, MonsterPartKind PartKind, string? ParentPart,
    int? Cost, Usage? Usage, LinkTarget? Weapon, Spellcasting? Spellcasting, TextBlock? FormCondition, TextBlock Text);
public sealed record Usage(UsageKind Kind, int? Count, bool Each, int? RechargeMin, int? RechargeMax,
    string? Rest, int? SlotLevel, string Printed);

// Reading library.db (the four queries)
public interface ILibraryReader
{
    LibraryEntry? GetEntry(LibraryId id);
    IReadOnlyList<LibraryEntry> GetEntriesByType(EntryType type);
    IReadOnlyList<StoredLink> GetLinksFrom(LibraryId id);
    LibraryVersionInfo GetVersion();
}
public sealed record StoredLink(LibraryId From, string? FromPart, string Location, int? SpanStart, int? SpanLength,
    LinkTarget Target, LibraryId? ResolvedTarget);
public sealed record LibraryVersionInfo(int SchemaVersion, string LibraryVersion, string ContentHash);

// Validation and import (used by tools/LibraryImport and the parser)
public interface ILibraryFileValidator
{
    ValidationReport ValidateFile(Stream content, string relativePath);
}
public interface ILibraryImporter
{
    ImportResult Import(IReadOnlyList<LibraryFileSource> files, string databasePath);
}
public sealed record LibraryFileSource(string RelativePath, Func<Stream> Open);
public sealed record ValidationIssue(string RuleId, string File, string? Location, string Message);
public sealed record ValidationReport(IReadOnlyList<ValidationIssue> Errors);
public sealed record ImportResult(bool Succeeded, IReadOnlyList<ValidationIssue> Errors,
    LibraryVersionInfo? Version, IReadOnlyList<PendingLinkReport> StillPending);
```

The JSON uses a `form` property to tell link shapes apart. Whether System.Text.Json's polymorphic records support that property and the kebab-case enum names without a custom converter is unverified (section 12).

## 7. Validation rules and error messages

Every rule is an error: the parser refuses to write, and LibraryImport stops and leaves library.db unchanged. There are no warnings at this layer; creature-rules lint and its expected-warning list are separate. Every message starts with the file and the JSON Pointer (the path to the failing value, such as `/entries/12/body/actions/0`), shown below as `{where}`. Every import message ends with "Import stopped; library.db was not changed." Limits marked PH are placeholders, to be tuned after the first extraction.

| Rule | Check | Checked by | Message |
| --- | --- | --- | --- |
| V-FILE-1 | File size at most 50 MB (PH) | Import, before parsing | `{file} is {size} MB; a library file may be at most 50 MB.` |
| V-FILE-2 | File is UTF-8 JSON | Parser, import | `{file} is not valid JSON at line {line}, column {column}: {detail}.` |
| V-FILE-3 | `schemaVersion` is 1 | Parser, import | `{file} uses library schema version {n}; this app reads version 1. Rebuild the library files with the matching parser.` |
| V-FILE-4 | At most 10,000 entries per file (PH) | Import | `{file} has {n} entries; the limit is 10,000.` |
| V-FILE-5 | Every entry's edition, set and type match the file wrapper | Parser, import | `{where}: entry {id} is {value}, but the file is {expected}.` |
| V-FILE-6 | An SRD file's `attribution` equals Core's attribution constant | Parser, import | `{file}: the SRD attribution statement is missing or differs from the app's copy.` |
| V-SCH-1 | The file is valid against the JSON Schema | Parser, import | `{where}: {validator detail}.` (an unknown field reads `unknown field "{name}"`) |
| V-ID-1 | Every library ID has the form `edition:type:source:name#part` with segments of a–z, 0–9 and single hyphens | Schema, LibraryId.Parse | `{where}: "{value}" is not a valid library ID. Expected edition:type:source:name, with optional #part.` |
| V-ID-2 | An entry's ID segments equal its edition, type and source, and the ID has no #part | Parser, import | `{where}: ID {id} does not match the entry's {field} "{value}".` |
| V-ID-3 | No library ID appears twice, across all files being imported | Import (cross-file) | `Duplicate library ID {id} in {file} at {where}; it was first defined in {firstFile}. IDs must be unique.` |
| V-ID-4 | No part appears twice within one entry | Parser, import | `{where}: part #{part} is used twice in {id}. Each sub-entry part must be unique within its entry.` |
| V-ID-5 | Every legendary-action part starts with `legendary-` | Parser, import | `{where}: legendary option #{part} must start with "legendary-".` |
| V-SET-1 | An `srd` entry has source `srd51`, and every library ID inside an SRD file has source `srd51` | Parser, import | `{where}: the SRD set may only refer to srd51 entries; found {value}.` |
| V-TXT-1 | Every text is Unicode NFC | Parser, import | `{where}: text is not in Unicode normalization form C.` |
| V-TXT-2 | No character outside the Basic Multilingual Plane | Parser, import | `{where}: character U+{code} at position {n} is outside the Basic Multilingual Plane.` |
| V-TXT-3 | A text holds at most 20,000 UTF-16 code units and 500 spans (PH) | Import | `{where}: text has {n} {units or spans}; the limit is {limit}.` |
| V-SPN-1 | Each span lies inside its text: start ≥ 0, start + length ≤ text length | Parser, import | `{where}: span {start}+{length} runs past the end of its text ({textLength}).` |
| V-SPN-2 | Spans are sorted by start and don't overlap | Parser, import | `{where}: spans at {a} and {b} overlap.` |
| V-SPN-3 | A span covers its target's name or an allowed mention form; a pending link's printed name equals the covered text | Library lint at import | `{where}: span covers "{covered}", which is not a name or allowed form of {target}.` |
| V-LNK-1 | An `entry` link resolves to an entry, or an entry's part, in the same library | Import (cross-file) | `{where}: link target {id} does not exist in this library.` |
| V-LNK-2 | A link's target type matches the kind its field allows (for example, `creatureType` links only to creature-type entries) | Import | `{where}: {field} must link to a {kind} entry; {id} is a {type}.` |
| V-LNK-3 | No link crosses editions | Parser, import | `{where}: link to {id} crosses editions; links stay within {edition}.` |
| V-LNK-4 | A closed set's members resolve; a group set's group is used by at least one monster | Import | `{where}: closed set member {id} does not exist.` / `{where}: no monster belongs to group "{group}".` |
| V-LNK-5 | Filter terms other than `except` appear only for kind `monster`; crMin is not above crMax | Parser, import | `{where}: filter term {term} is not allowed for kind {kind} in schema version 1.` |
| V-LNK-6 | Each spell link in a spellcasting pool has a span over the same name in that part's text | Parser, import | `{where}: pool spell "{name}" has no matching span in the trait's text.` |
| V-LNK-7 | `partKind` appears only with kind `class` or `race` | Schema, import | `{where}: part kind {partKind} needs kind class or race.` |
| V-MON-1 | A `parentPart` names another part of the same entry, and that part holds the usage | Parser, import | `{where}: parent part #{part} is not a part of {id}.` |
| V-MON-2 | A `variant` has a parent with role `variant-of` that resolves to a stat block; a `stat-block` has no parent | Parser, import | `{where}: variant {id} needs a variant-of parent stat block.` |
| V-MON-3 | Every Armor Class item after the first has a condition; the first has none, or a form condition (one naming a form, SRD 5.1 pp.326–328) | Parser, import | `{where}: Armor Class item {n} needs a condition, or the first item's condition doesn't name a form.` |
| V-MON-4 | Ability scores name each of the six fixed ability IDs once; saving throws name each at most once | Parser, import | `{where}: ability {id} is missing or listed twice.` |
| V-MON-5 | Usage fields match the kind: `recharge` needs rechargeMin ≤ rechargeMax; `per-day` needs count; `slots` needs count and slotLevel | Parser, import | `{where}: usage "{printed}" of kind {kind} is missing {field}.` |
| V-MON-6 | `legendaryActions` and `legendaryIntro` are both present or both absent | Parser, import | `{where}: legendary options and their introduction must appear together.` |
| V-MON-7 | A damage modifier lists at least one damage type, unless it has damageSource | Parser, import | {where}: a damage defense needs a damage type or a damage source. |
| V-MON-8 | The legendary count equals the number printed in the introduction text ("can take N legendary actions") | Parser, import | {where}: legendary count {count} doesn't match the introduction, which prints {printed}. |

Ability IDs in ability scores and saving throws are exempt from V-LNK-1 until ability entries ship, since they are fixed IDs (section 10). V-ID-3 is the duplicate-ID import failure in the enforcement map.

## 8. Worked example

The goblin (SRD 5.1 p.315) shows the whole shape, with its printed values. Version 1 has no equipment, skill, language, damage-type or creature-type entries, so every link here is pending. Span offsets count UTF-16 code units; every character here is ASCII, so they equal character positions. A part's text starts after its printed name. Spans for rules terms in the trait (such as the actions it names) follow the parser spec's linking rules and aren't shown. The goblin is printed under the Giants group heading but stands alone by the type rule, so it has no `group`.

```json
{
  "id": "5e14:monster:srd51:goblin",
  "edition": "5e14",
  "type": "monster",
  "name": "Goblin",
  "set": "srd",
  "source": "srd51",
  "pages": { "start": 315, "end": 315 },
  "body": {
    "entryKind": "stat-block",
    "size": "Small",
    "creatureType": { "form": "pending", "printedName": "humanoid", "kind": "creature-type" },
    "typeTags": ["goblinoid"],
    "alignment": { "value": "neutral evil", "printed": "neutral evil" },
    "armorClass": [
      { "value": 15,
        "source": { "text": "leather armor, shield",
          "spans": [
            { "start": 0, "length": 13, "links": [ { "form": "pending", "printedName": "leather armor", "kind": "equipment" } ] },
            { "start": 15, "length": 6, "links": [ { "form": "pending", "printedName": "shield", "kind": "equipment" } ] } ] } }
    ],
    "hitPoints": { "average": 7, "dice": "2d6" },
    "speed": { "printed": "30 ft.", "modes": [ { "mode": "walk", "feet": 30 } ] },
    "abilityScores": [
      { "ability": "5e14:ability:srd51:strength", "score": 8, "modifier": -1 },
      { "ability": "5e14:ability:srd51:dexterity", "score": 14, "modifier": 2 },
      { "ability": "5e14:ability:srd51:constitution", "score": 10, "modifier": 0 },
      { "ability": "5e14:ability:srd51:intelligence", "score": 10, "modifier": 0 },
      { "ability": "5e14:ability:srd51:wisdom", "score": 8, "modifier": -1 },
      { "ability": "5e14:ability:srd51:charisma", "score": 8, "modifier": -1 }
    ],
    "skills": [ { "skill": { "form": "pending", "printedName": "Stealth", "kind": "skill" }, "bonus": 6 } ],
    "senses": {
      "text": { "text": "darkvision 60 ft., passive Perception 9",
        "spans": [ { "start": 27, "length": 10, "links": [ { "form": "pending", "printedName": "Perception", "kind": "skill" } ] } ] },
      "passivePerception": 9
    },
    "languages": {
      "text": { "text": "Common, Goblin",
        "spans": [
          { "start": 0, "length": 6, "links": [ { "form": "pending", "printedName": "Common", "kind": "language" } ] },
          { "start": 8, "length": 6, "links": [ { "form": "pending", "printedName": "Goblin", "kind": "language" } ] } ] },
      "links": [
        { "form": "pending", "printedName": "Common", "kind": "language" },
        { "form": "pending", "printedName": "Goblin", "kind": "language" } ]
    },
    "challenge": { "rating": "1/4", "xp": 50 },
    "traits": [
      { "part": "nimble-escape", "name": "Nimble Escape", "partKind": "trait",
        "text": { "text": "The goblin can take the Disengage or Hide action as a bonus action on each of its turns.", "spans": [] } }
    ],
    "actions": [
      { "part": "scimitar", "name": "Scimitar", "partKind": "action",
        "weapon": { "form": "pending", "printedName": "Scimitar", "kind": "equipment" },
        "text": { "text": "Melee Weapon Attack: +4 to hit, reach 5 ft., one target. Hit: 5 (1d6 + 2) slashing damage.",
          "spans": [ { "start": 74, "length": 8, "links": [ { "form": "pending", "printedName": "slashing", "kind": "damage-type" } ] } ] } },
      { "part": "shortbow", "name": "Shortbow", "partKind": "action",
        "weapon": { "form": "pending", "printedName": "Shortbow", "kind": "equipment" },
        "text": { "text": "Ranged Weapon Attack: +4 to hit, range 80/320 ft., one target. Hit: 5 (1d6 + 2) piercing damage.",
          "spans": [ { "start": 80, "length": 8, "links": [ { "form": "pending", "printedName": "piercing", "kind": "damage-type" } ] } ] } }
    ]
  }
}
```

(The `/* … */` notes are shorthand for this page; JSON files hold no comments.)

Fragments for recorded cases:

```json
// Frog: CR 0 printing 0 XP, and no Actions section (SRD 5.1 pp.258, 372)
"challenge": { "rating": "0", "xp": 0 }

// Efreeti: "3/day: enlarge/reduce, tongues" is one shared pool (SRD 5.1 p.310)
"spellcasting": { "pools": [ {
  "usage": { "kind": "per-day", "count": 3, "each": false, "printed": "3/day" },
  "shared": true,
  "spells": [
    { "form": "pending", "printedName": "enlarge/reduce", "kind": "spell" },
    { "form": "pending", "printedName": "tongues", "kind": "spell" } ] } ] }

// A metallic dragon's breath options share the parent's recharge (SRD 5.1 pp.291–303)
{ "part": "breath-weapons", "name": "Breath Weapons", "partKind": "action",
  "usage": { "kind": "recharge", "rechargeMin": 5, "rechargeMax": 6, "printed": "Recharge 5–6" },
  "text": { "text": "PH", "spans": [] } },
{ "part": "fire-breath", "name": "Fire Breath", "partKind": "action", "parentPart": "breath-weapons",
  "text": { "text": "PH", "spans": [] } }

// A legendary option always takes the prefix
{ "part": "legendary-tail-attack", "name": "PH: printed name", "partKind": "legendary-action",
  "text": { "text": "PH", "spans": [] } }
```

## 9. Versioning

The library has two versions: the **schema version** (the shape of the files) and the **library version** (the exact content a campaign is pinned to).

- **Schema version 1.** An integer, written in every file wrapper and in library.db's meta table. Any change to the schema files, even adding one optional field or one filter term, makes a new integer. The app reads exactly one schema version. Since library.db is rebuilt from the files and the SRD set JSON is regenerated in the same pull request as a schema change, nothing ever reads an older shape.
- **Library version string.** `<edition>-s<schema version>-<12 hex>`, for example `5e14-s1-3fa9c2e81b07`. The 12 hex characters are the start of the content hash.
- **Content hash.** SHA-256 over every imported file, taken in ordinal order of relative path; for each file the hash input is its relative path in UTF-8, one zero byte, the file's bytes, one zero byte. The SRD-only build hashes the SRD set alone; a build with a private set loaded hashes both, so it gets its own version. meta stores all 64 hex characters.
- **What changes the library version.** Any byte change in a file: new entries, a pending link that now resolves, a corrected value, or a change to the parser's documented normalization (which is part of the public library contract). A campaign stays on its pinned version until the GM reviews the change set.
- **library.db.** No migrations. On start, if meta's schema version differs from the app's, the app rebuilds library.db from the files and never reads the mismatched one.

## 10. What stays out of version 1

| Left out | Why | Arrives with |
| --- | --- | --- |
| Every body except monster (spell, equipment, magic item, class, race, feat, background and the rest) | Version 1 is the envelope plus the monster body, so the first library.db can be built and checked end to end | Later schema versions, in build order |
| The template body | It needs its own body; the Half-Dragon Template (SRD 5.1 pp.320–321) is printed among the monsters but is not a stat block. The parser skips its text and lists it as a deferred type | A later schema version; until then the example's template link stays pending |
| Small vocabulary entries (conditions, damage and creature types, languages, skills, abilities) | Decided for version 1: their links stay pending until their types ship | A later schema version |
| Existence checks on ability IDs | The six ability IDs are fixed, but ability entries don't exist yet | The ability type, with the fixed-IDs golden test |
| Filter terms other than creature type, CR, size and exceptions | No monster field needs them | The bodies that need them |
| Parsed attacks and saves (attack bonus, reach, range, damage dice, save DC) | The first combat tracker has the GM type in every result, and no SRD-only check reads them; they stay in text with spans. Alternate hit values and form-dependent statistics stay as printed text for the GM | A later schema version, with the combat tracker spec |
| Lair content in the SRD set | SRD 5.1 prints none, only the rules on p.260. The empty lair fields are in version 1 so a private set can fill them | Never in the SRD set; a test checks it stays empty |
| Trait triggers, and automating swarm or shape-change rules | Decided as GM reminders for the first build | Their own specs |
| Stat blocks printed inside magic items | They are in the magic item files, which the version 1 parser doesn't read | The magic item body |
| Private-set overlays and aliases | Private sets aren't built yet, and the public schema stays SRD-only | The private set work |
| A search index in library.db | Deferred to the library browser | Module 1 |

## 11. Automated checks

Each check is written before or with the code it guards, and the guard files can't be edited by the task they check.

| Check | What it proves | Rules covered | Enforcement map row |
| --- | --- | --- | --- |
| Golden SRD ID snapshot | Every entry ID and part ID in the SRD set matches a committed snapshot; any change to the slug code or a type name fails CI. The snapshot file is a review-gate guard | V-ID-1, V-ID-5 | Slug rule is frozen |
| Duplicate-ID import failure | A file pair with a repeated ID, and an entry with a repeated part, each stop the import with the exact message; library.db's bytes are unchanged afterwards | V-ID-3, V-ID-4 | Library IDs are unique (validation at the boundary) |
| Schema conformance | The committed SRD set validates against the schema files, and one minimal failing file per V-rule produces exactly that rule's message | All V-rules | Validation at the boundary |
| Schema and C# types match | Each SRD file read into the C# records and written back gives identical bytes, and a property the schema has but the records lack fails | V-SCH-1 | New row proposed: Library schema and C# types match |
| Malformed and oversized files | Truncated JSON, a 51 MB file, 10,001 entries and an over-long text each fail with their message | V-FILE-1, -2, -4, V-TXT-3 | Validation at the boundary |
| Link-span lint | Out-of-range, overlapping and wrong-name spans fail; non-NFC and non-BMP text fail | V-SPN-1 to -3, V-TXT-1, -2 | Link spans valid (validation at the boundary) |
| Link resolution | Entry links resolve in the same edition, closed sets resolve, no SRD link has a non-SRD source | V-LNK-1 to -4, V-SET-1 | Library links resolve (validation at the boundary) |
| Schema-version rebuild | A library.db stamped with another schema version is rebuilt, never read | Section 9 | library.db matches its schema version |
| Attribution in SRD files | An SRD file whose attribution differs from Core's constant fails | V-FILE-6 | SRD attribution present |
| SRD lair fields empty | No SRD entry has a lair (owner's decision, 2026-12-04) | Section 5, Lair | Validation at the boundary |
| Legendary count lint | Every legendary block's count matches its printed introduction | V-MON-6, V-MON-8 | Validation at the boundary |
| Speed form golden tests | The four lycanthropes' form speeds parse to condition-carrying modes (SRD 5.1 pp.326–328) | Section 5, speed | SRD parser golden cases (specified in the SRD parser spec) |

The byte-for-byte regeneration of the SRD set from the pinned PDF ("SRD set is reproducible") and the extraction-report checks belong to the SRD parser spec.

## 12. Unverified items, open items and attribution

**Unverified (check before use; the compiler and tests are the final word):**

- A .NET JSON Schema validator that supports draft 2020-12, is maintained and has an Apache-2.0-compatible license. JsonSchema.Net is the first candidate to check, and nothing about it is confirmed here. If none passes, the fallback is draft-07, which has no `unevaluatedProperties`; the envelope would then select the body by a `oneOf` on `type`, which this spec would be amended to show.
- Whether System.Text.Json's polymorphic records accept the `form` property as a type discriminator, and kebab-case enum names, without a custom converter.
- Microsoft.Data.Sqlite's license and current version, checked before it is added.

**Open items.** The placeholders were filled on 2026-12-04 from SRD 5.1 pages: sizes, alignments, challenge ratings, rest wording, the legendary introduction, lair actions (none printed) and the goblin. A weighted pair of alignments such as the Cloud Giant's (SRD 5.1 p.312) stores null plus each value with its percent (owner, 2026-12-04). No open items remain.

**Attribution.** This spec describes data extracted from the System Reference Document 5.1, used under CC-BY-4.0. Every public SRD library file carries SRD 5.1's attribution statement word for word in its `attribution` field, from the single constant in Core (SRD 5.1 p.1). Page citations here are to SRD 5.1 only.
