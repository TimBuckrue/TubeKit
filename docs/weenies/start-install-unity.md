<!-- kind: tutorial -->
# Install Unity

Unity 6000.3.3f1, the one version TubeKit works with.

## What you will make

Unity Hub and the Unity editor 6000.3.3f1 on your PC, signed in with a free Personal license. Unity is the program you
make items in. Unity Hub is a second, smaller program that installs Unity's versions and opens your projects.

## What you need

- A PC as [What you need](start-what-you-need.md) says, connected to the internet.
- An email address for a free Unity account.

## Steps

Unity Hub is Unity's program, not TubeKit's, so these steps have no pictures. The names in bold are the ones Unity
Hub shows today. When Unity changes them, look for the closest name.

1. Open [Unity's download page](https://unity.com/download) in your browser and download Unity Hub for Windows.

   The installer, `UnityHubSetup.exe`, is in your Downloads folder.

2. Run `UnityHubSetup.exe` and install Unity Hub with the installer's own choices.

   Unity Hub starts.

3. Sign in, or press the button to make an account, and follow Unity's pages until Unity Hub shows you signed in.

   Unity Hub shows its main window with **Projects** and **Installs** on the left.

4. When Unity Hub asks for a license, choose the free **Personal** license.

   Without a license, Unity does not start. Unity Hub keeps the license for this PC.

5. Open [Unity's download archive](https://unity.com/releases/editor/archive) in your browser.

   The page lists every Unity version.

6. Find **Unity 6000.3.3f1** in the list and press its **Install** button. Look for exactly `6000.3.3f1`: not
   6000.3.2, not 6000.3.4, and not 6000.4.

   The number is not a typing mistake. Unity Hub and Unity's pages offer a newer version first, `6000.3.31f1`, whose
   name looks almost the same. It is another version. H3VR2 is made with 6000.3.3f1, so that is the one to install.

   Your browser asks to open Unity Hub. Allow it. Unity Hub shows 6000.3.3f1 with a list of modules to add.

7. Uncheck every module in the list.

   Nothing is checked. TubeKit needs none of the modules, Visual Studio included. You can add one later.

8. Press **Install**.

   Unity Hub downloads and installs the editor. **Installs** shows 6000.3.3f1 with a bar until it is done. This takes a
   while.

## Check it worked

**Installs** in Unity Hub lists **Unity 6000.3.3f1** with no bar under it.

## If it did not work

| You see | Do this |
| --- | --- |
| Another version in **Installs**, such as 6000.3.4f1 | Install 6000.3.3f1 as well, from steps 5 to 8. Versions sit side by side. Your TubeKit project opens in 6000.3.3f1 by itself. |
| The browser does not open Unity Hub in step 6 | Start Unity Hub, press **Installs**, then **Install Editor**, and look for 6000.3.3f1 under **Archive**. |
| Unity Hub says the license is missing or expired | Open Unity Hub's settings, find **Licenses**, and add the free **Personal** license again. |

## Next

- [Make a Unity project for your mod](start-unity-project.md): a project with TubeKit for Unity in it.
