# The style guide

For writers of TubeKit 4 Weenies. The reader has never opened Unity and has never written code. Every page is
written for that reader, and every page keeps these rules. `python tools\docs\check_weenies.py` and
`python tests\docs\test_docs.py` check the ones a script can check.

## Words

- Strict and to the point. Say what to do and what happens. No line that says again what the line before it said.
- No filler and no cheering. Never `simply`, `easily`, `just`, `obviously`, `of course`, `let's`, `awesome`, or
  `don't worry`. No exclamation marks.
- No semicolons. No dashes as punctuation. No dots or bullets between words as separators.
- American English with Oxford commas: color, behavior, gray, a, b, and c. Unity's, the game's, and other programs'
  own names keep their spelling: MonoBehaviour.
- The title is the only playful part. The pages are plain.
- Second person, present tense: "Press **Build**. The output says `Build: ok`."
- One name for one thing, the name the screen shows. The [glossary](glossary.md) explains the game's words
  once: VendO, ConfiguR, the Hub, the Facility, a template.
- Never name a third-party product the project keeps out of its text. `tests\docs\test_docs.py` lists them, and fails
  a page that names one, in code too.
- No person's name, no player's name, and no folder of a real PC. Examples are `C:\RETUBED`, `C:\MyMod`, and
  `yourname`.
- Never show the game's own code, recovered or not, and never put the game's files in an example. Example content is
  your own: Unity's shapes, TubeKit's starters, and TubeKit's sample mod "Rail Kit" by `yourname`.
- Teach only what works. A feature that has not passed in the game gets a line on the Not yet page, not a tutorial.

## Steps

- Numbered. One action per step.
- After the action, on its own line, the result the reader should see. A reader who does not see it stops there and
  goes to "If it did not work".
- Click targets in bold, exactly as the screen writes them: **Build and Install**, **Add Component**.
- A menu path in bold with `>` between its levels: **TubeKit > TubeKit Window**. Menus are never pictured: Unity's
  menus cannot be captured by the picture tools, and the text is enough.
- A field and its value: set **Mass** to `1.2`.
- A step that needs a picture points at its callout: `press **Make Sheets** (2 in the picture)`. The number is one of
  the callouts of the last picture above the step.

## Commands, paths, and output

- A command in a `powershell` block of its own, one command per line, ready to paste. Full paths, from
  `C:\RETUBED\app\python\python.exe`, unless the page set `$R` or a `.cmd` file runs it.
- Output in a `text` block, never a picture of a terminal, so a reader can search it and copy it. Show only the
  lines that matter, as they appear.
- A path in the text in code: `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log`.
- C# in a `csharp` block, starting with its `// compile:` line, as `tests\docs\test_docs.py` requires. Prefer
  `// compile: page` snippets and a link to the recipe with the whole file over a second copy of the whole file.

## Pictures

- Every picture is a shot in `tools\docs\shots.json`. The shot's ID is the file name: `img/<id>.png` for the
  editor and the launcher, `img/<id>.jpg` for the game. Pages live in this folder, pictures in `img`.
- Shot IDs start with the page's group: `start-`, `item-`, `gun-`, `hand-`, `level-`, `convert-`, `code-`, `test-`,
  `release-`, `campaign-`, `fix-`, `ref-`. Then what the picture shows: `item-rail-light-add-toggle`.
- Never taken by hand. `python tools\docs\shots.py` takes the shot, and `annotate` draws its callouts, so a picture
  is taken again the same way after TubeKit changes.
- At most 1200 pixels wide and 400 KB. A game picture is a JPEG. An editor picture is cropped to the part the step
  is about: a window, not the whole screen.
- Editor pictures are taken with Unity's UI scaling at 150 percent, so their text reads larger than a reader's own
  editor at 100 percent and stays readable when GitHub fits a picture to its page. A window's content is at most 800
  points wide (1200 pixels) and 840 points high, which fits above the taskbar of a 2560 x 1440 screen at that scale. A page shows the picture as it
  is, without a width of its own.
- Callouts on an editor picture are placed in points or fractions of the picture, never pixels, so they stay in place
  when the scale changes.
- Callouts: numbered badges, boxes, and arrows, in one color, drawn by `tools\docs\annotate.py`. Number them in the
  order the steps use them, from 1. A number sits beside what it marks, never on its text. Dim the rest of a busy
  picture with `dim` rather than adding more callouts.
- A picture where a click target is not obvious, and one of the result. Not one per step.
- Alt text says what the picture shows, in words a reader who cannot see it can follow: "The TubeKit window with
  the Build button marked 1 and the Output marked 2". Never "screenshot".
- A picture shows `C:\RETUBED`, `yourname`, and the sample mod only. A shot whose setup would show a real PC's folder
  is set up again, never blurred.

## Links

- Relative links only, to files of this repository, so the pages turn into a website later as they are.
- Every page is one click from the [index](README.md), in one row. A page links the pages it needs before it, and
  ends with Next.
- The rest of TubeKit's documentation is the advanced layer: link a section of [UNITY.md](../UNITY.md), a recipe, or
  the API reference for every detail, instead of copying it.
