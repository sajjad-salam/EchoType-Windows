---
type: "query"
date: "2026-12-01T06:35:24.198682+00:00"
question: "Why do text-shortcut images appear in ChatGPT as image.png cards with Upload failed?"
contributor: "graphify"
outcome: "useful"
source_nodes: ["Paster", "Paster.CopyImageToClipboard", "Paster.ReplaceTypedContent", "TextExpander"]
---

# Q: Why do text-shortcut images appear in ChatGPT as image.png cards with Upload failed?

## Answer

Expanded from graph vocabulary: [paster, image, clipboard, paste, shortcut, content, bitmap, png]. The stored shortcut images are valid PNGs (correct 89504E470D0A1A0A signatures). The failure was CopyImageToClipboard publishing the registered PNG clipboard format as byte[], which WinForms serializes as a CLR array instead of exposing raw PNG bytes; Chromium created image.png items but their payload was invalid. Changed the PNG format to a MemoryStream, retained a native bitmap fallback, reused original stored PNG bytes without re-encoding, increased the delay between rich parts to 500ms, and stopped replacing a final image with a space. A real Windows clipboard smoke test read back System.IO.MemoryStream with byte-for-byte identical PNG data and a valid signature. Debug and Release builds pass with zero warnings.

## Outcome

- Signal: useful

## Source Nodes

- Paster
- Paster.CopyImageToClipboard
- Paster.ReplaceTypedContent
- TextExpander