// TubeKit's Items test mod: a BepInEx plugin that depends on TubeKit. It reads the made-up item packages beside its DLL
// (items\: a cube prop and a rail attachment, written by tests\items\make_vectors.py; parts\: attachments with lasers,
// sights, a scope, mounts of a type of the package's own, and a foregrip, written by make_parts.py), lists them in the
// VendO, declares a mount type in code, and adds the self-test suites "items" (SelfTestItems.cs) and "attachments"
// (SelfTestAttachments.cs). looks\ (format 9's materials, make_vectors.py) is read for the suite "items-looks"
// (SelfTestLooks.cs). It builds nothing until a suite runs.
using BepInEx;
using TubeKit;

namespace TubeKitItemsTest
{
    [BepInPlugin(Guid, "TubeKit Items Test", "0.1.0")]
    [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    public partial class ItemsTestMod : BaseUnityPlugin
    {
        public const string Guid = "tubekit.tests.items";
        internal TubeMod Mod;
        internal ItemPackage Package;
        internal ItemPackage PartsPackage;
        internal ItemPackage LooksPackage;
        internal string CodeMountType;

        void Awake()
        {
            Mod = TubeMod.Register(this);
            Package = Mod.Items.LoadPackage("items");
            Mod.Vendo.AddPackage(Package);
            PartsPackage = Mod.Items.LoadPackage("parts");
            Mod.Vendo.AddPackage(PartsPackage);
            CodeMountType = Mod.Items.AddMountType("TestCodeRail", "Test Code Rail");
            LooksPackage = Mod.Items.LoadPackage("looks");
            AddSuite();
            AddPartsSuite();
            AddLooksSuite();
        }

        partial void AddSuite();

        partial void AddPartsSuite();

        partial void AddLooksSuite();
    }
}
