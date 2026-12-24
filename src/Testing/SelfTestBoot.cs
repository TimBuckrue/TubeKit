// The SelfTest module's start, called once from Kit.Start. It reads the command line. When a suite is asked for
// (-tubekit-selftest <GUID>:<suite>), it arms the runner (results file, watchdogs, focus-pause handling) and the
// feature is Available. Otherwise nothing of the self-test runs, nothing is patched, and the feature is Off.
// Owner: the Testing module.
namespace TubeKit.Backend
{
    internal static class SelfTestBoot
    {
        internal static void Boot()
        {
            // the content listing (tools\tubekit.py content) is armed by its own switch, -tubekit-content-list
            ContentList.Arm();
            // the template sheets (tools\tubekit.py templates) by theirs, -tubekit-template-sheets
            TemplateSheets.Arm();
            // the hand sheet (tools\tubekit.py hands) by its own, -tubekit-hand-sheet
            HandSheets.Arm();
            // the item sheet (tools\tubekit.py items, or templates and hands with --item-sheets) by its own, -tubekit-item-sheet
            ItemSheets.Arm();
            if (!SelfTestRunner.Arm())
            {
                TubeFeatures.SelfTest.Set(FeatureState.Off, "The game was not started for a self-test.");
                return;
            }
            TubeFeatures.SelfTest.SetAvailable();
        }
    }
}
