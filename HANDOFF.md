# Handoff

Written 2026-12-29 at the end of the prototype session. Updated the same day after the lessons were built.

## What the owner wants

A Duolingo-like web app tailored to them, for **Bangla** (knows very little), **Mandarin** (knows some) and **Hindi** (added at their request on 2026-12-29; their level was not asked).

- Goals: speak and understand, read the scripts, write or type them, and learn vocabulary for topics they choose.
- **Exercises, not flashcards.** Flashcards were built, and removed on 2026-12-29 because the owner does not like them. Don't bring them back. Spaced repetition stays, behind the exercises.
- **AI mixed reading**, their own idea: ordinary English reading where some sentences are replaced by their translation.
- Less gamification than Duolingo.
- Used on both phone and computer, with synced progress.
- Hosted on **Azure**, not on Claude. C# preferred; they suggested Blazor.

## Where things stand

- `prototype/` works as plain HTML, CSS and JavaScript. It relied on Claude's artifact hosting for sign-in, database, AI and some voice, and none of that carries over.
- The real app is in `src/`, with tests in `tests/`. Modules, lessons, practice, the alphabet charts and the word list work locally on SQLite, and progress is saved on the server. Make sentences works with sample sentences and is ready for Claude, but has never been run with a real key. The reader, writing pages, sign-in and Azure voices are not built.
- No Azure resources exist, and there is no GitHub remote.
- A hosted copy of the prototype is still on the owner's Claude account, private to them. Any progress saved there is not in this repo.

The prototype was tested in a browser with fake AI and storage: study, grading, undo, typing, the reader, adding words from the reader, AI card suggestions, tracing, stroke-order loading, and phone width.

**Not tested in the prototype:** real AI output, sync between two devices, real audio, and completing a whole stroke-order drawing.

## Open questions for the owner

1. ~~Blazor or Angular?~~ **Settled 2026-12-29: Blazor.**
2. **Bangladesh or West Bengal Bangla?** The starter cards assume Bangladesh (পানি, not জল).
3. ~~AI provider?~~ **Settled 2026-12-29: Claude.** Billed by use, separately from any Claude plan. No key exists yet.
4. **Monthly budget** for Azure and AI. Check current prices before choosing tiers.
5. **Sign-in:** Microsoft or Google account.

Question 4 comes next: no key should be added before the owner has agreed to the cost.

## Proposed setup

The owner has confirmed Blazor. The rest was recommended and not objected to; App, Backend and SQLite are built.

| Part | Choice | Reason |
|---|---|---|
| App | Blazor Web App, .NET 10, WebAssembly for interactive pages | Instant response on a phone; Blazor Server needs a constant connection |
| Backend | ASP.NET Core API in the same solution | Keeps AI and speech keys on the server |
| Data | EF Core: SQLite in development, Azure SQL when hosted | Migrations differ between the two, so test against SQL Server before deploying |
| Sign-in | External account, allow-listed to the owner | No passwords; nobody else can spend AI credit |
| AI | Claude, behind `ISentenceWriter` | Samples stand in while there is no key |
| Voice | Azure AI Speech | Bangla audio cannot depend on the device; the dev PC's browser had no Bangla voice |
| Hosting | Azure App Service | Simple deployment |

Found on the machine: .NET SDK 10.0.405 and 8.0, Azure CLI, Azure Functions tools, Docker, git, GitHub CLI. Whether `az` and `gh` are signed in was not checked.

## How the app is laid out

- `src/LanguageApp.Core`: cards, `Scheduler`, `LessonPlan`, `Marking`, `Tiles`, `Answers`. No database or browser code, so server and browser share it.
- `src/LanguageApp`: server. `Api.cs` has the endpoints, `Data/` the database, migrations and first-run seeding.
- `src/LanguageApp.Client`: pages that run in the browser. `Learner.cs` holds the shared state and does the saving.

Every page with exercises that count or are practised uses `ExerciseRunner`, on top of `LessonRun` in Core: answering, misses, "My answer was right too", moving on. The page only decides what a result means. The Exercises page shows single demos and does not need it. Searching for words is `Answers.Finds`, wherever there is a search box.

Pages: Modules (home, a path) → a module's groups → a Lesson on the module or on one group. Practise brings back words from every module, and its second tab, Make sentences, combines words the learner picks. All words is where words are added and edited. Alphabet has the Bangla and Hindi scripts and the Mandarin radicals. Exercises shows every kind of exercise.

Decisions made while building:

- **The owner wants the app organised in modules** (2026-12-29), each with a list of single words, a list of short sentences, and buttons to practise them. A module is a card's `Topic`; there is no separate table. Typing a new module name on a card creates the module.
- **Modules form a path, and all of them are open** (owner's choice, 2026-12-29). `LearningPath` highlights the next one: it carries on from the furthest module begun in a lesson, so skipping ahead moves it. The learner's own modules are listed apart.
- **Words are laid out in named groups** (owner asked, 2026-12-29), such as "Meat and fish" in Food. The group is `section` in the JSON and `Card.Section` in the database. Each starter word is in a group of 2 to 5, kept together in path order; a test checks this. Sentences have no groups. A module's page shows its groups as cards, plus one for its phrases and sentences, and each opens a page with just that group and a lesson on it (owner, 2026-12-29). `VocabList` draws the tiles there and in All words, where modules fold open.
- **Pinyin and phonetics can be turned off everywhere** (owner, 2026-12-29), because they were reading those and not the script. `Sound` is the only component that shows them, so use it wherever a word appears. When off, a button shows one word's at a time, but not while a question is still open. Answers may still be typed in pinyin or phonetics, and the correction then shows them. The setting is kept in the browser, not synced. Don't write romanisation in notes.
- **All languages share one path** (owner, 2026-12-29). A module is a set of meanings, and each meaning has cards in every language, linked by `Card.Meaning`. Progress belongs to the card, so it is separate per language. The buttons at the top turn each language on or off, in any mix, and at least one stays on. `Card.Languages` is the list; to add a language, start there, then `Languages.cs`, the JSON, a font and colours.
- **Hindi verbs and adjectives show gender.** Cards use the masculine form, `also` accepts the feminine one, and a note gives it. There are many ways to write Hindi in Latin letters or with and without certain dots, so `Answers.Key` treats the common ones as equal, except where the ending changes the meaning.
- **Differences in grammar or custom go in `Card.Note`**, shown with the answer and in the module's lists. In the JSON a meaning's `note` is about Bangla and Mandarin; each Hindi card has its own `note` instead, so learners only see remarks on the languages they have on. One meaning may have several cards in a language (ভাই is 哥哥 and 弟弟), each with its own English.
- **"I know this already"** on a module or group marks its new cards in one language as known. They come back in three to five weeks.
- **Practise** is a lesson without a module (`LessonScope.Practice`). It draws on words already started, those due first, and introduces nothing new. It replaced Study and Review. There is no daily limit on new words.

- **Lessons are the main way through a module** (owner, 2026-12-29), because they wanted to translate as in Duolingo and HelloChinese, not flip cards. No hearts or points. No AI is involved.
  - Six exercises: choose, match pairs, build from tiles, type, listen and build, and read (give a word's pinyin or phonetics; owner asked, 2026-12-29). Reading is chosen from four while a word is new and typed after that. Tones are optional, and common spellings of the same Bangla sound count as equal. Listening needs a voice on the device. The dev PC's browser has only a Mandarin one, so there is none for Bangla or Hindi there yet.
  - "I can't listen now" (owner asked, 2026-12-29) drops the listening exercises from the lesson without counting them and keeps them off for 15 minutes. Kept in the browser.
  - The Exercises page (owner asked, 2026-12-29) shows a live example of every exercise. Nothing there counts. Add new kinds to it.
  - Every direction between English and the languages that are on: 2, 6 or 12. The learner ticks the ones to practise, and the browser remembers them. `LessonPlan` uses each about equally.
  - About 14 exercises in one language, 18 in two and 20 in three, easy to hard. New words are shown first. Missed exercises return at the end.
  - Results feed the schedule through `Scheduler.AfterExercise`: right is Good, wrong is Again. A card asked before it is due gains nothing when right, and comes back the same day when wrong.
- **Right answers:** `also` in the JSON lists other accepted answers, on a meaning for English and on a card for its own language. "My answer was right too" adds the learner's own to the card (`Accepted`, `AcceptedEnglish`). Small slips in longer Latin-letter words pass with a warning.
- **`apart` marks a meaning whose languages do not say quite the same.** It is only translated to and from English. Where the question leaves gender open, 他 and 她 both count.
- **Chinese tiles are cut by the pinyin**, which is spaced by word, one syllable to a character. So the pinyin on a Mandarin sentence must be spaced by word. A test checks every starter sentence.
- **The browser schedules, the server stores.** Grading is applied at once and saved in the background, with retries. Only the browser knows the learner's local day. Closing the page while offline loses unsaved answers.
- **Learning cards store a UTC time, review cards a calendar day** (`DueOn`), so changing time zone does not shift reviews.
- **Each card has a version.** A save from a device with an old copy is refused, and that device then shows the saved card.
- **Starter cards have editions** (`Starter.Edition`, and `since` in the JSON). On start, an older database gets the new cards and any new module, group, order or kind for the old ones. Progress is kept, and deleted cards stay deleted. Cards are matched by language and word, so a corrected spelling or pronunciation does not reach an existing database yet. Changed English does, if the old text is kept in `was`.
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
- Exercises only use Again and Good. Hard and Easy are left in `Scheduler` from the flashcards.
- "Day" means the learner's local day. The server must not use UTC or its own clock's day.

### Make sentences (`/practise/sentences`)

The owner's idea (2026-12-29): choose words or groups, or a preset, and have AI write sentences that combine them.

- The browser sends card ids, not text. `POST /api/sentences` looks the words up, adds up to 80 started words as filling, and returns up to 8 sentences in every chosen language, with other right answers and the meaning of each word.
- `ISentenceWriter` has two versions. `ClaudeWriter` is used once `Claude:ApiKey` is set; `Claude:Model` is optional and defaults to `claude-opus-5-6`. Otherwise `SampleWriter` picks existing sentences from the modules, so nothing wrong is learned from a sample. The page says which one it was.
- The key is read only from that setting, never from `ANTHROPIC_API_KEY`, so the app cannot spend by accident. Tests blank it. To set it locally: `dotnet user-secrets set "Claude:ApiKey" "<key>" --project src/LanguageApp`.
- `MadeSentence.Usable` checks everything a writer returns and drops what could not be practised. It cannot judge whether a sentence is natural or correct, so the learner can drop one with "This seems off".
- Results do not change the schedule of the words, because a missed sentence does not show which word was the trouble. A kept sentence becomes ordinary cards in the module "My sentences" and starts on the schedule.
- Presets are in `WordPreset`. The situations name modules and groups, so renaming those in the starter content means changing them there too.
- Letters and radicals do not combine into sentences, so picking them adds words that contain them.
- The endpoint can cost money and there is no sign-in yet. **Do not host it before there is one.**
- To judge with the owner when a key exists: how natural the Bangla is, the difficulty, the waiting time and the real cost of a request (the server logs the tokens).

### Reader (`sentences`, `pages`, `mixPage`, `ruby`)

**The plan has changed since the prototype** (discussed with the owner, 2026-12-29). They want excerpts, later perhaps books, that are mostly English with some words or phrases in Bangla or Mandarin, and that shift towards the language as they learn more words. So what gets swapped depends on the words they know from lessons, not on a fixed percentage of sentences. Proposed stages: single words (mostly nouns, because Bangla endings and word order change), then phrases, then whole sentences. The notes below describe the prototype's sentence version; the last stage can reuse them.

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

Magenta (rickshaw-art) for Bangla, cobalt (porcelain) for Mandarin, burnt orange (block print) for Hindi, green for any mix, light and dark, navigation at the bottom on phones. Fonts: Anek Latin, Anek Bangla, Anek Devanagari, Noto Sans SC. `style.css` should mostly carry over.

Pronunciation above words needs `ruby-align: center` and an inline-block wrapper around the word. Without them the browser stretches Bangla letters apart (চা becomes "চ া").

## Content

- `content/starter-cards.json`: 20 modules with 273 meanings (155 words, 118 phrases or sentences), as 277 Bangla, 279 Hindi and 283 Mandarin cards, with notes and accepted answers. The words are in 53 groups. The order in the file is the path order.
- `content/bangla-letters.json` (86) and `content/hindi-letters.json` (91): letters, vowel signs, other signs, common joined letters (not all of them) and numerals, in groups.
- `content/radicals.json`: the 214 traditional radicals in order, 40 of them also in five "Start with these" groups. A test checks the characters against Unicode's list. Meanings, pinyin and examples still need a check by someone who knows them.
- These three are built into `LanguageApp.Core`, not stored in the database. `Letters` makes the charts and the practice. Example words come from the starter cards. Practice results are not saved or scheduled.

These were written by Claude and have **not been checked by a native speaker**.

## Suggested build order

1. Done: solution with a shared library, server, client and tests.
2. Done: scheduling in the shared library.
3. Done: words and progress on SQLite, seeded from `content/`.
4. Done: modules as one path shared by both languages, with words, sentences, lessons and mixed tests. Make sentences is built and waits for a key. Next: the reader that grows with known words. Judge real output with the owner early: translation quality and difficulty are the biggest unknowns.
5. Sign-in, then Azure deployment, once prices are agreed.
6. Azure voices, then the writing pages.
7. Later: speaking practice with pronunciation feedback.

Get steps 1 to 4 running locally before creating anything on Azure.
