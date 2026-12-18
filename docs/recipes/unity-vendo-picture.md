# A VendO picture, in the Unity editor

The picture the VendO shows for an item, taken in the editor. The picture camera uses the same framing, lighting, and
ground as the pictures TubeKit draws in the game, and writes the picture in the VendO's own form. An item without a
picture gets one drawn in the game, so this is for a view of your own choosing.

You need an item with an **ID**. See [UNITY.md](../UNITY.md#the-vendo).

## The steps

1. **Open the camera.** Select the item and choose **TubeKit > VendO Picture**, or press **Take Picture** on its
   TubeKit Item. The window shows the item as the VendO shows it, and follows the selection.
2. **Choose the view.** **View**: Side (the default for an attachment), Three Quarter (the default for a prop), or
   Free. Free has **Turn**, degrees about the item's up axis, and **Tilt**, degrees down toward it.
3. **Set the switches.** The picture shows each toggle's **Starts On** state. The item's own lights are off.
4. **Take it.** Press **Take Picture**. It writes `<ID> Picture.png` beside the item's prefab and sets it as the
   item's **Icon** in the VendO group.
5. **Take it again** after the model changes. The file is written over.

## What you see

The line under the button says `Saved as <path>.` The VendO group's Icon field holds the new texture. After a build,
the package has `icons\<ID>.png`, and the VendO shows it.

## Notes

- **The form.** The VendO shows every picture at 3:1 from a 1024 x 512 texture. The camera writes it 1024 x 512, drawn
  1.5 times narrower than true, as the game's own pictures.
- **A picture of your own** must have the same size and form. Any other size is an error at the check.
- **No picture.** Leave Icon empty, and TubeKit draws one from the item in the game, the side view for an
  attachment. The window says so.
- **No ID.** The camera refuses: `The item needs an ID of letters, digits, and underscores before it gets a picture.`
- **No render pipeline.** The camera needs the project set up: run **TubeKit > Set Up Project**.
- **Nothing drawn.** An item with no mesh cannot be pictured: `The item draws nothing. Give it a mesh.`

See [UNITY.md](../UNITY.md#the-vendo), and [vendo-picture.md](vendo-picture.md) for a picture drawn in code.
