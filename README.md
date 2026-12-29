# LanguageApp

A personal app for learning Bangla and Mandarin: translation lessons, flashcards with spaced repetition, a reader that swaps some English sentences into the language being learned, and handwriting practice.

Status: vocabulary modules, lessons, review and scheduled flashcards work locally. The reader, writing practice, sign-in and Azure hosting are still to come. Read [HANDOFF.md](HANDOFF.md) first.

Run it with `dotnet run --project src/LanguageApp --launch-profile http`, then open http://localhost:5145. Run the tests with `dotnet test`.

- `HANDOFF.md`: goals, decisions, behaviour to carry over, build order
- `src/`, `tests/`: the app (Blazor, ASP.NET Core, SQLite) and its tests
- `content/`: starter cards and Bangla letters as JSON, loaded into the database on start
- `prototype/`: the prototype, as a reference for behaviour and looks

Run the prototype with Node: `node prototype/test/serve.js`, then open http://localhost:4173/stub.html (fake AI and storage) or http://localhost:4173 (no AI, saves in the browser).
