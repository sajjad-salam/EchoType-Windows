---
type: "query"
date: "2026-11-30T18:17:01.860673+00:00"
question: "Fix text shortcuts that paste Obsidian image embeds as literal links and simplify multiple-image entry."
contributor: "graphify"
outcome: "useful"
source_nodes: ["TextShortcutContentForm", "ImageReferences", "TextShortcutsForm", "Paster", "TextShortcut"]
---

# Q: Fix text shortcuts that paste Obsidian image embeds as literal links and simplify multiple-image entry.

## Answer

Expanded from graph vocabulary: [shortcut, content, image, references, form, paste, text, clipboard]. The issue was that TextShortcutContentForm stored Obsidian embeds as ordinary text and never called ImageReferences.Extract. Replaced the ordered block editor with one multiline text box and a bottom image list. Users can select multiple images in one file dialog or paste clipboard images. On Save, Obsidian/Markdown image references are resolved (up to 50 for shortcuts), removed from text with whitespace preserved, converted to embedded PNG parts, and appended after the text. Unresolved image references block Save instead of being pasted literally. Verified the user's two named files exist in the configured Obsidian vault. Debug and Release builds pass with zero warnings.

## Outcome

- Signal: useful

## Source Nodes

- TextShortcutContentForm
- ImageReferences
- TextShortcutsForm
- Paster
- TextShortcut