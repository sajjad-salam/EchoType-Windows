---
type: "query"
date: "2026-11-30T18:04:33.995960+00:00"
question: "Implement text shortcuts containing multiple images in their exact positions."
contributor: "graphify"
outcome: "useful"
source_nodes: ["TextShortcut", "TextShortcutsForm", "TextExpander", "Paster", "Settings"]
---

# Q: Implement text shortcuts containing multiple images in their exact positions.

## Answer

Expanded from graph vocabulary: [text, shortcut, shortcuts, expander, paste, image, clipboard, form, settings]. Implemented ordered TextShortcutPart values with embedded PNG image bytes and backward-compatible legacy text. TextShortcutsForm now opens TextShortcutContentForm to add multiline text, choose multiple images, paste an image, reorder, and remove parts. TextExpander preserves the single clipboard paste for text-only shortcuts and routes mixed content through Paster.ReplaceTypedContent, which erases the trigger once and pastes each text/image part in order. Settings load and settings import normalize and preserve rich parts. Debug and Release builds both pass with zero warnings.

## Outcome

- Signal: useful

## Source Nodes

- TextShortcut
- TextShortcutsForm
- TextExpander
- Paster
- Settings