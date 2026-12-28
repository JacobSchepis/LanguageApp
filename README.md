# LanguageApp

A personal app for learning Bangla and Mandarin: flashcards with spaced repetition, a reader that swaps some English sentences into the language being learned, and handwriting practice.

Status: a working HTML/JavaScript prototype exists. The real app (C#, hosted on Azure) has not been started. Read [HANDOFF.md](HANDOFF.md) first.

- `HANDOFF.md`: goals, decisions, behaviour to carry over, build order
- `content/`: starter cards and Bangla letters as JSON, ready to seed a database
- `prototype/`: the prototype, as a reference for behaviour and looks

Run the prototype with Node: `node prototype/test/serve.js`, then open http://localhost:4173/stub.html (fake AI and storage) or http://localhost:4173 (no AI, saves in the browser).
