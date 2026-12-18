# The page template

For writers of TubeKit 4 Weenies. Copy the block below into a new page, named as its row in the [index](README.md)
names it, and fill it in. Read the [style guide](_style.md) first. When the page is written, change its row in the
index from `Title (not written yet)` to a link, and the same in the "I want to..." table when it is there. Then run
`python tools\docs\check_weenies.py`.

A tutorial page has every part below, in this order. A page that explains instead of guiding (a tour, a reference
page, the glossary) leaves out the `kind` line and keeps only the parts it needs, but still starts with the title and
the one-line goal, and ends with Next.

````markdown
<!-- kind: tutorial -->
# A rail light with a switch

A flashlight that clicks onto a gun's rail and turns on and off with a button.

![The work light on a rifle's rail in the game, shining on a wall](img/item-rail-light-in-game.jpg)

## What you will make

One or two sentences on the result, and what the reader can do with it after this page.

## What you need

- [Make a Unity project for your mod](start-unity-project.md), done once.
- The game closed.
- Anything else, each with the page that gets it.

## Steps

1. One action, with its click target in bold: choose **GameObject > TubeKit > Rail Light**.

   The expected result: a prefab named `Rail Light` in your mod's `Items` folder, selected.

2. One action. When its click target is hard to find, a picture follows the step, and the step names the callout:
   press **Add Toggle** (1 in the picture).

   ![The TubeKit Item inspector of the work light, with Add Toggle marked 1](img/item-rail-light-add-toggle.png)

   The expected result.

3. Commands are in a block of their own, one command per line, with the output a reader should see as text:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py hands
   ```

   ```text
   hand.json, 2 models, 1 item
   ```

## Check it worked

How the reader sees that it worked: what the game shows, what the TubeKit window says, a line in the log. With a
picture when it helps.

## If it did not work

| You see | Do this |
| --- | --- |
| The most likely cause, as the reader sees it | The fix, in one or two sentences. |
| The second | The fix. |
| The third | The fix. Link the page in "When something goes wrong" that has the rest. |

## Next

- [The page that follows from this one](item-checks.md): one line on why.
- [The full reference for this feature](../UNITY.md#lights-and-switches): every field.
````

## The parts

| Part | What goes in it |
| --- | --- |
| `<!-- kind: tutorial -->` | First line of a tutorial. The checker then holds the page to the headings below. |
| Title | `# ` and the thing made, as its row in the index says it. |
| The goal | One sentence under the title: what the page makes. |
| The result picture | Optional. The finished thing, so the reader knows where the page goes. |
| What you will make | One or two sentences. |
| What you need | Pages done before this one, each linked, and what must be true (the game closed). |
| Steps | Numbered. One action per step, then its expected result on its own line. |
| Check it worked | What the reader sees when it worked. |
| If it did not work | A table of the three most likely causes, as the reader sees them, and the fix. |
| Next | Two to four links: the next page, and the reference for every detail. |
