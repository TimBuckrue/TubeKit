# The test failed

Reading the FAIL lines and the pictures.

A test runs your mod in the game on the desktop and checks it: **Test in Game** in Unity, `test.cmd` in a code project.
When a check fails, the test says which, why, and where, and leaves pictures and logs to look at.

## Where the result is

**In Unity**, the line under the buttons says `Test`, the date and time, and the counts, such as
`Test 2026-12-21 14:30: 38 passed, 2 failed.` The Output ends with the failed checks and a summary, and the problem
list has `The test in the game failed 2 of 40 checks. The output names each one.` The test's pictures show under the
line. Click one to open it.

**In a code project**, `test.cmd` prints the failed checks, then one last line that starts `PASS` or `FAIL`.

## A FAIL line

```text
  FAIL Crate: its picture is not black: brightness 1.2 of 255  [stage Crate]
self-test yourname.railkit:items: 39 passed, 1 failed
FAIL yourname.railkit:items: 39 passed, 1 failed (finished: failed) (94 s)
```

Your lines differ. Each FAIL line has three parts:

- **What was checked**: here, `Crate: its picture is not black`.
- **Why it failed**, after the last colon: what the test saw, here a brightness of 1.2 of 255.
- **The stage** in brackets: the part of the test it ran in, such as `the VendO's list` or the item's own ID.

The last line gives the counts, then in brackets how the run ended and why, and the seconds it took. The test of a Unity mod and the checks it
makes are listed in [Testing in the game](../UNITY.md#testing-in-the-game).

## How the run ended

The words in brackets on the last line say how the run ended.

| You see | What it means | Do this |
| --- | --- | --- |
| `finished` and `failed` | Every check ran, and some failed. | Read each FAIL line and fix what it names. |
| `stage-timeout` and `a stage took too long` | A stage did not end in its time. The checks after it did not run. | The last FAIL line is `watchdog`, with the stage. Read the game's log of the run, below. |
| `frozen` and `the game froze` | The game drew no picture for two minutes. | Read the game's log of the run. A crash of the game is a bug: see [Report a bug](fix-report-a-bug.md). |
| `the self-test did not end` | The game closed before the test was done. | The game's log of the run says why. |
| `TubeKit did not load (see LogOutput.log)` | TubeKit was not in the run. | Install TubeKit on RETUBED's Mods page. |
| `the game ended before the self-test wrote its results (see LogOutput.log)` | The game closed early, or did not start. | Read `LogOutput.log` of the run. |

## The pictures and the files

Every file of a run is in one folder. In Unity: `C:\RailKit\TubeKitBuild\RailKit\selftest_out\items`. In a code
project: `selftest_out` in the project's folder.

| File | What it holds |
| --- | --- |
| `items_Crate.png` and the other pictures | Your items as the game drew them in the test. Look at them: a test can pass while an item looks wrong. |
| `yourname.railkit.items.selftest.txt` | Every line of the run, as it happened. |
| `yourname.railkit.items.selftest.json` | The results: each check with its stage and detail, and each picture. |
| `LogOutput.log` | BepInEx's log of the run: your mod's lines, TubeKit's, and the game's errors. |
| `logs\` | The game's own log of the run. |

The test never touches your own game: it runs with only TubeKit and your mod, in a save folder of its own, and keeps
nothing.

## Common failures

| A FAIL line such as | Do this |
| --- | --- |
| `Crate: in the VendO's list` | The item is not listed. Check its **Listed** box in the VendO group, and the line `Item ... was left out:` in `LogOutput.log`. |
| `Crate: comes to rest within 6 s`, or `Crate: stays above the ground` | Its colliders: see [My item looks or acts wrong](fix-item-looks-wrong.md). |
| `Crate: its picture is not black` | The item draws nothing the game can see: see [My item looks or acts wrong](fix-item-looks-wrong.md). |
| `Pistol: three pulls fire three shots out of the muzzle` | Check the gun's **Muzzle** point and its magazine and round. See [Your first pistol](gun-first-pistol.md). |
| `Pistol _MainGrip, right hand: the hand is on the grab point at its shape` | The detail says the log has the reason: search `LogOutput.log` of the run for the grab point's name. |
| `the feature Items.Hands is available for the package's hand shapes`, or another feature | TubeKit turned that part off on this game build. See [After a game update](fix-after-game-update.md). |

## Next

- [Test in Game from Unity](test-in-game-unity.md): what the test checks, step by step.
- [Report a bug](fix-report-a-bug.md): a failure that is TubeKit's, not your mod's.
- [tools\README.md](../../tools/README.md#the-self-test-in-the-game): the results file in every detail.
