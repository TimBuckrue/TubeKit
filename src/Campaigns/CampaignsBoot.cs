// The Campaigns module's start, called once from Kit.Start: its patches go in, or campaigns are off with one warning.
// Owner: the Campaigns module.
namespace TubeKit.Backend
{
    internal static class CampaignsBoot
    {
        internal static void Boot() => CampaignSystem.Boot();
    }
}
