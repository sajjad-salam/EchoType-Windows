---
type: "query"
date: "2026-11-30T17:30:35.393480+00:00"
question: "Trace the text-shortcut editor, storage, expander, clipboard, and existing image paste path before implementing multiple inline images."
contributor: "graphify"
outcome: "useful"
source_nodes: ["TextShortcutsForm", "TextShortcut", "Settings", "TextExpander", "Paster.ReplaceTypedText", "Paster.DeliverImage"]
---

# Q: Trace the text-shortcut editor, storage, expander, clipboard, and existing image paste path before implementing multiple inline images.

## Answer

Expanded from original query via graph vocab: [text, shortcut, shortcuts, expander, replacement, image, images, paste, clipboard, form, settings]. The current flow is TextShortcutsForm -> TextShortcut/Settings -> TextExpander -> Paster.ReplaceTypedText. TextShortcut stores only Trigger and Text. Paster already supports a separate single-image clipboard path through DeliverImage/CopyImageToClipboard, but no ordered mixed text-and-multiple-image payload. A product decision is required: inline rich content preserving image positions versus images appended after the text.

## Outcome

- Signal: useful

## Source Nodes

- TextShortcutsForm
- TextShortcut
- Settings
- TextExpander
- Paster.ReplaceTypedText
- Paster.DeliverImage