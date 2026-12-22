# A mount type of your own, in the Unity editor

A dovetail for a mod's own sights: a riser carries it on top of a Picatinny rail, and a small sight fits it and
nothing else. No game attachment goes on the dovetail, and the sight goes on no game rail. The same as data and in
code is [mount-type.md](mount-type.md).

You need a project made and set up as [UNITY.md](../UNITY.md#make-a-project) says.

## The steps

1. **Declare the type.** On the profile, under Definitions, add a row to **Mount Types**: ID `Dovetail`, Name
   `Dovetail`, Template `1913Rail`. The template's fit is copied: it slides and snaps as a Picatinny rail.
2. **Make the riser.** Choose **GameObject > TubeKit > Rail Attachment** and name it `DovetailRiser`. Press **Add
   Mount** on its TubeKit Item. On the new `Mount` child's TubeKit Mount, choose `Dovetail, the mod's own` with the
   search button (it writes `own:Dovetail`), and set **Length** to 0.04. The rail runs along the part's z axis, with
   attachments on its y side. The Scene view draws it.
3. **Make the sight.** Make another Rail Attachment, `DovetailBlock`. In its Attachment settings, set **Mounts** to
   `own:Dovetail` with the search button.
4. **A gun of your own** takes it too: on a TubeKit Point with **Own Rail**, set **Mount Type** to `own:Dovetail`.
5. **Test it.** Press **Test in Game** in the TubeKit window.

## What you see

After **Build and Install**, put the riser on a gun's top rail and bring the block to the riser's top: it snaps on. The
block does not go on the gun's own rails, and the game's lasers and sights do not go on the riser.

## Notes

- **An undeclared `own:<ID>`** is an error, and **Declare Mount Type** adds it to the profile with the Template
  `1913Rail`. A declared type nothing uses is a warning.
- **Keep the ID** between releases. Its content ID holds the mod's content module, so another mod's `Dovetail` is
  another type. **Content ID** keeps one from an earlier release.

See [UNITY.md](../UNITY.md#mounts-and-mount-types).
