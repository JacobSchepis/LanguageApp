# LanguageApp

A personal app for learning Bangla, Hindi and Mandarin: translation lessons with spaced repetition, a reader that swaps some English sentences into the language being learned, and handwriting practice.

Status: vocabulary modules, lessons, practice and alphabet charts work locally. Make sentences shows samples until a Claude API key is set. The reader, writing practice, sign-in and Azure hosting are still to come. Read [HANDOFF.md](HANDOFF.md) first.

Run it with `dotnet run --project src/LanguageApp --launch-profile http`, then open http://localhost:5145. Run the tests with `dotnet test`.

- `HANDOFF.md`: goals, decisions, behaviour to carry over, build order
- `src/`, `tests/`: the app (Blazor, ASP.NET Core, SQLite) and its tests
- `content/`: starter cards (loaded into the database on start), and Bangla and Hindi letters and Mandarin radicals, as JSON
- `prototype/`: the prototype, as a reference for behaviour and looks

Run the prototype with Node: `node prototype/test/serve.js`, then open http://localhost:4173/stub.html (fake AI and storage) or http://localhost:4173 (no AI, saves in the browser).
