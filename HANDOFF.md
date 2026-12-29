# Handoff

Written 2026-12-29 at the end of the prototype session. Updated the same day after the lessons were built.

## What the owner wants

A Duolingo-like web app tailored to them, for **Bangla** (knows very little) and **Mandarin** (knows some).

- Goals: speak and understand, read the scripts, write or type them, and learn vocabulary for topics they choose.
- **Flashcards** with spaced repetition.
- **AI mixed reading**, their own idea: ordinary English reading where some sentences are replaced by their translation.
- Less gamification than Duolingo.
- Used on both phone and computer, with synced progress.
- Hosted on **Azure**, not on Claude. C# preferred; they suggested Blazor.

## Where things stand

- `prototype/` works as plain HTML, CSS and JavaScript. It relied on Claude's artifact hosting for sign-in, database, AI and some voice, and none of that carries over.
- The real app is in `src/`, with tests in `tests/`. Modules, lessons, Study and the word list work locally on SQLite, and progress is saved on the server. The reader, writing pages, AI, sign-in and Azure voices are not built.
- No Azure resources exist, and there is no GitHub remote.
- A hosted copy of the prototype is still on the owner's Claude account, private to them. Any progress saved there is not in this repo.

The prototype was tested in a browser with fake AI and storage: study, grading, undo, typing, the reader, adding words from the reader, AI card suggestions, tracing, stroke-order loading, and phone width.

**Not tested in the prototype:** real AI output, sync between two devices, real audio, and completing a whole stroke-order drawing.

## Open questions for the owner

1. ~~Blazor or Angular?~~ **Settled 2026-12-29: Blazor.**
2. **Bangladesh or West Bengal Bangla?** The starter cards assume Bangladesh (পানি, not জল).
3. **AI provider:** Claude or Azure OpenAI. Billed by use, separately from any Claude plan.
4. **Monthly budget** for Azure and AI. Check current prices before choosing tiers.
5. **Sign-in:** Microsoft or Google account.

Question 3 comes next: the reader needs it.

## Proposed setup

The owner has confirmed Blazor. The rest was recommended and not objected to; App, Backend and SQLite are built.

| Part | Choice | Reason |
|---|---|---|
| App | Blazor Web App, .NET 10, WebAssembly for interactive pages | Instant response on a phone; Blazor Server needs a constant connection |
| Backend | ASP.NET Core API in the same solution | Keeps AI and speech keys on the server |
| Data | EF Core: SQLite in development, Azure SQL when hosted | Migrations differ between the two, so test against SQL Server before deploying |
| Sign-in | External account, allow-listed to the owner | No passwords; nobody else can spend AI credit |
| AI | One interface with swappable providers | Keeps question 3 open |
| Voice | Azure AI Speech | Bangla audio cannot depend on the device; the dev PC's browser had no Bangla voice |
| Hosting | Azure App Service | Simple deployment |

Found on the machine: .NET SDK 10.0.405 and 8.0, Azure CLI, Azure Functions tools, Docker, git, GitHub CLI. Whether `az` and `gh` are signed in was not checked.

## How the app is laid out

- `src/LanguageApp.Core`: cards, `Scheduler`, `StudyQueue`, `LessonPlan`, `Marking`, `Tiles`, `Answers`. No database or browser code, so server and browser share it.
- `src/LanguageApp`: server. `Api.cs` has the endpoints, `Data/` the database, migrations and first-run seeding.
- `src/LanguageApp.Client`: pages that run in the browser. `Learner.cs` holds the shared state and does the saving.

Pages: Modules (home, a path) → a module's word list and sentence list → Lesson (the main button), Flashcards (Study) or Review. Study without a module covers everything. All words is where words are added and edited.

Decisions made while building:

- **The owner wants the app organised in modules** (2026-12-29), each with a list of single words, a list of short sentences, and buttons to review them. A module is a card's `Topic`; there is no separate table. Typing a new module name on a card creates the module.
- **Modules form a path, and all of them are open** (owner's choice, 2026-12-29). `LearningPath` highlights the next one: it carries on from the furthest module begun in a lesson or Study, so skipping ahead moves it. Review does not move it. The learner's own modules are listed apart.
- **Bangla and Mandarin share one path** (owner, 2026-12-29). A module is a set of meanings, and each meaning has cards in both languages, linked by `Card.Meaning`. Progress belongs to the card, so it is separate per language. The learner picks Bangla, Mandarin or Both.
- **In Both, Recall and Type ask the two languages together**, and each is graded on its own. Study pairs them only when both are due. Recognise and Listen mix single cards. `StudyQueue.WithPartners` does the pairing.
- **Differences in grammar or custom go in `Card.Note`**, shown with the answer and in the module's lists. One meaning may have several cards in a language (ভাই is 哥哥 and 弟弟), each with its own English.
- **"I already know this"** marks a new card, or a module in one language, as known. It comes back in three to five weeks and does not use up the day's new cards.
- **Review and Study are different.** Review (`ReviewRound`) runs through a module's whole list on demand, repeats missed words and never changes the schedule. Study follows the schedule.

- **Lessons are the main way through a module** (owner, 2026-12-29), because they wanted to translate as in Duolingo and HelloChinese, not only flip cards. No hearts or points. No AI is involved.
  - Five exercises: choose, match pairs, build from tiles, type, and listen and build. Listening needs a voice on the device, so there is none for Bangla yet.
  - Six directions between English, Bangla and Mandarin. The learner ticks the ones to practise, and the browser remembers them. `LessonPlan` uses each about equally.
  - About 12 exercises in one language and 16 in both, easy to hard. New words are shown first. Missed exercises return at the end.
  - Results feed the schedule through `Scheduler.AfterExercise`: right is Good, wrong is Again. A card asked before it is due gains nothing when right, and comes back the same day when wrong.
  - Lessons ignore the daily limit on new cards, but what they introduce counts towards it.
- **Right answers:** `also` in the JSON lists other accepted answers, on a meaning for English and on a card for its own language. "My answer was right too" adds the learner's own to the card (`Accepted`, `AcceptedEnglish`). Small slips in longer Latin-letter words pass with a warning.
- **`apart` marks a meaning whose Bangla and Mandarin do not say quite the same.** It is only translated to and from English. Where the question leaves gender open, 他 and 她 both count.
- **Chinese tiles are cut by the pinyin**, which is spaced by word, one syllable to a character. So the pinyin on a Mandarin sentence must be spaced by word. A test checks every starter sentence.
- **The browser schedules, the server stores.** Grading is applied at once and saved in the background, with retries. Only the browser knows the learner's local day. Closing the page while offline loses unsaved answers.
- **Learning cards store a UTC time, review cards a calendar day** (`DueOn`), so changing time zone does not shift reviews.
- **Each card has a version.** A save from a device with an old copy is refused, and that device then shows the saved card.
- **Starter cards have editions** (`Starter.Edition`, and `since` in the JSON). On start, an older database gets the new cards and any new module, order or kind for the old ones. Progress is kept, and deleted cards stay deleted. Cards are matched by language and word, so a corrected spelling or pronunciation does not reach an existing database yet. Changed English does, if the old text is kept in `was`.
- **There is no sign-in, so the API is open to anyone who can reach it.** Keep it on localhost until step 5.
- Fonts still come from Google Fonts.
- The local database is `src/LanguageApp/languageapp.db`. Git ignores it, and it holds real progress, so don't delete it.

## Behaviour to carry over

`prototype/app/app.js` is the reference. Function names are given so they can be found.

### Scheduling (`schedule`, `queue`)

A card is new, learning or in review. Ease starts at 2.5 and never goes below 1.3. Intervals are capped at 365 days.

| State | Again | Hard | Good | Easy |
|---|---|---|---|---|
| New or learning, first step | first step, 1 min | same step, 6 min | second step, 10 min | review, 4 days |
| Learning, second step | first step, 1 min | same step, 6 min | review, 1 day | review, 4 days |
| Review | learning second step, 5 min; interval × 0.3 (min 1); ease − 0.2 | interval × 1.2, at least +1 day; ease − 0.15 | interval × ease, at least +2 days | interval × ease × 1.3, at least +3 days; ease + 0.15 |

- The multiplication uses the ease from before the change.
- A lapsed card keeps its reduced interval and returns to it on Good. Easy gives that interval or 4 days, whichever is longer.
- Order: learning cards due now, then reviews due by the end of the day, then new cards, then learning cards due within 20 minutes.
- Default 10 new cards a day per language, with a "Learn 5 more" option. The owner's own cards come before starter cards.
- "Day" means the learner's local day. The server must not use UTC or its own clock's day.

### Study (`study`, `modeOf`, `judge`)

- Modes: Recognise, Recall, Listen, Type. A brand-new card always shows the word first, whatever the mode.
- Typed answers accept the script or the romanisation, ignoring case, spaces, punctuation and tone marks. The learner still grades themselves.
- One-step undo. Keys: space to reveal, 1 to 4 to grade, Z to undo.

### Reader (`sentences`, `pages`, `mixPage`, `ruby`)

**The plan has changed since the prototype** (discussed with the owner, 2026-12-29). They want excerpts, later perhaps books, that are mostly English with some words or phrases in Bangla or Mandarin, and that shift towards the language as they learn more words. So what gets swapped depends on the words they know from Study, not on a fixed percentage of sentences. Proposed stages: single words (mostly nouns, because Bangla endings and word order change), then phrases, then whole sentences. The notes below describe the prototype's sentence version; the last stage can reuse them.

1. Our code splits the English into numbered sentences, keeping `"Where is it?" he asked.` in one piece, and into pages of about 1,400 characters.
2. The AI gets the numbered list and how many to swap (10% to 100%, default 30%). It picks sentences whose meaning can be guessed from context, and is told the learner's level and up to 80 words they have studied.
3. It replies with one JSON object per line: sentence number, translation, romanisation, and a word list with meanings. Lines appear on the page as they arrive, and malformed ones are skipped.
4. Sentences that aren't swapped always show the original text, never an AI copy.
5. Tapping a swapped sentence shows the English, the pronunciation and each word. Tapping a word makes a flashcard with that sentence as its example.
6. Mixed pages are saved, so rereading costs nothing.

If sentence splitting ever changes, saved mixes stop lining up. Store the split sentences with the reading in the new version.

### Other AI use (`writeStory`, `suggest`)

Write a short English piece on a requested topic, then mix it. Suggest 12 cards on a topic, which the owner ticks before they are added. The prompts are in these functions. Treat all AI output as text, never HTML.

### Writing (`write`, `ink`, `strokes`)

- Bangla: freehand tracing over a grey letter. No stroke-order data was found or searched for.
- Mandarin: `hanzi-writer` 3.7.3 with `hanzi-writer-data` 2.0.1, which needs JavaScript interop in Blazor. Serve both from the app and check their licences.

### Looks

Magenta (rickshaw-art) for Bangla, cobalt (porcelain) for Mandarin, green for both together, light and dark, navigation at the bottom on phones. Fonts: Anek Latin, Anek Bangla, Noto Sans SC. `style.css` should mostly carry over.

Pronunciation above words needs `ruby-align: center` and an inline-block wrapper around the word. Without them the browser stretches Bangla letters apart (চা becomes "চ া").

## Content

- `content/starter-cards.json`: 20 modules with 271 meanings (154 words, 117 phrases or sentences), as 275 Bangla and 281 Mandarin cards, with 74 notes and accepted answers. The order in the file is the path order.
- `content/bangla-letters.json`: 82 letters, vowel signs, joined letters and numerals.

These were written by Claude and have **not been checked by a native speaker**.

## Suggested build order

1. Done: solution with a shared library, server, client and tests.
2. Done: scheduling in the shared library.
3. Done: Cards and Study on SQLite, seeded from `content/`.
4. Done: modules as one path shared by both languages, with words, sentences, lessons and mixed tests. Next: AI interface and the reader that grows with known words. Judge real output with the owner early: translation quality and difficulty are the biggest unknowns.
5. Sign-in, then Azure deployment, once prices are agreed.
6. Azure voices, then the writing pages.
7. Later: speaking practice with pronunciation feedback.

Get steps 1 to 4 running locally before creating anything on Azure.
