// Drives ArmsCatalog (src\Testing\Backend\ArmsPick.cs), the picking rules of SelfTestArms.MagazineFor, RoundFor,
// GunFor, HasMode, Capacity, and BaseVelocity, on a made-up content listing, and prints one line per finding for
// tests\testing\test_pick.py. A pick prints its ID's last part, or "none: <why>".
using System;
using System.Collections.Generic;
using TubeKit.Backend;

static class PickDriver
{
    const string G = "extref://footlong.base/", M = "extref://yourname.mod/Item/";

    // the game: a pistol and its magazines (one a clip of the same fit), 9x19 loads and a blank, a rifle with its
    // magazines and round, a bolt action, a revolver fed by a speedloader, and a bolt action fed by a stripper clip.
    // The mod: a magazine and a round on the pistol's fit and caliber, and an own cartridge (a caliber and a fit of its
    // own) with a pistol, a magazine, and a round
    const string Listing = @"{""format"": 1, ""kind"": ""tubekit-content"", ""kinds"": {""items"": [
      {""id"": ""extref://footlong.base/G17Gen3"", ""name"": ""G17"", ""source"": ""game"", ""kind"": ""firearm"", ""action"": ""Automatic"",
       ""calibers"": [""extref://footlong.base/RoundType_9""], ""fits"": [""extref://footlong.base/RC_G""], ""listedCapacity"": 17, ""defaultRounds"": [""extref://footlong.base/Round_9_FMJ""], ""modes"": [""SemiAuto""]},
      {""id"": ""extref://footlong.base/G17Gen3Long"", ""name"": ""G17 long"", ""source"": ""game"", ""kind"": ""firearm"", ""action"": ""Automatic"",
       ""calibers"": [""extref://footlong.base/RoundType_9""], ""fits"": [""extref://footlong.base/RC_G""], ""listedCapacity"": 17, ""modes"": [""SemiAuto""]},
      {""id"": ""extref://footlong.base/GMag_10"", ""name"": ""10"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_G"", ""calibers"": [""extref://footlong.base/RoundType_9""], ""capacity"": 10},
      {""id"": ""extref://footlong.base/GMag_17rd"", ""name"": ""17"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_G"", ""calibers"": [""extref://footlong.base/RoundType_9""], ""capacity"": 17,
       ""defaultRound"": ""extref://footlong.base/Round_9_JHP""},
      {""id"": ""extref://footlong.base/GClip"", ""name"": ""clip"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_G"", ""calibers"": [""extref://footlong.base/RoundType_9""], ""capacity"": 17, ""container"": ""StripperClip""},
      {""id"": ""extref://footlong.base/Round_9_Blank"", ""name"": ""blank"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_9"", ""projectiles"": 0},
      {""id"": ""extref://footlong.base/Round_9_FMJ"", ""name"": ""fmj"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_9"", ""projectiles"": 1, ""baseVelocity"": 360},
      {""id"": ""extref://footlong.base/Round_9_JHP"", ""name"": ""jhp"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_9"", ""projectiles"": 1},
      {""id"": ""extref://footlong.base/M4A1"", ""name"": ""M4"", ""source"": ""game"", ""kind"": ""firearm"", ""action"": ""Automatic"",
       ""calibers"": [""extref://footlong.base/RoundType_556""], ""fits"": [""extref://footlong.base/RC_Stanag""], ""listedCapacity"": 30, ""modes"": [""SemiAuto"", ""FullAuto""]},
      {""id"": ""extref://footlong.base/Mag_PM_10rd"", ""name"": ""10"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_Stanag"", ""calibers"": [""extref://footlong.base/RoundType_556""], ""capacity"": 10},
      {""id"": ""extref://footlong.base/Mag_PM_30rd"", ""name"": ""30"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_Stanag"", ""calibers"": [""extref://footlong.base/RoundType_556""], ""capacity"": 30},
      {""id"": ""extref://footlong.base/Mag_PMWindow_30rd"", ""name"": ""30w"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_Stanag"", ""calibers"": [""extref://footlong.base/RoundType_556""], ""capacity"": 30},
      {""id"": ""extref://footlong.base/Round_556"", ""name"": ""556"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_556"", ""projectiles"": 1},
      {""id"": ""extref://footlong.base/Bolty"", ""name"": ""bolt"", ""source"": ""game"", ""kind"": ""firearm"", ""action"": ""BoltAction"",
       ""calibers"": [""extref://footlong.base/RoundType_556""], ""fits"": [""extref://footlong.base/RC_Stanag""], ""modes"": [""Manual""]},
      {""id"": ""extref://footlong.base/Tube"", ""name"": ""tube"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_Tube"", ""calibers"": [""extref://footlong.base/RoundType_556""], ""capacityLength"": 300},
      {""id"": ""extref://yourname.mod/Item/Mag33"", ""name"": ""33"", ""source"": ""Mod"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_G"", ""calibers"": [""extref://footlong.base/RoundType_9""], ""capacity"": 33},
      {""id"": ""extref://yourname.mod/Item/Hot9"", ""name"": ""hot"", ""source"": ""Mod"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_9"", ""projectiles"": 1, ""baseVelocity"": 396},
      {""id"": ""extref://yourname.mod/Item/OwnPistol"", ""name"": ""own"", ""source"": ""Mod"", ""kind"": ""firearm"", ""action"": ""Automatic"",
       ""calibers"": [""extref://yourname.mod/Caliber/Own""], ""fits"": [""extref://yourname.mod/Fit/Own""], ""listedCapacity"": 17, ""defaultRounds"": [""extref://footlong.base/Round_9_FMJ""], ""modes"": [""SemiAuto""]},
      {""id"": ""extref://yourname.mod/Item/OwnMag"", ""name"": ""own"", ""source"": ""Mod"", ""kind"": ""magazine"", ""fit"": ""extref://yourname.mod/Fit/Own"", ""calibers"": [""extref://yourname.mod/Caliber/Own""], ""capacity"": 17},
      {""id"": ""extref://yourname.mod/Item/OwnRound"", ""name"": ""own"", ""source"": ""Mod"", ""kind"": ""round"", ""caliber"": ""extref://yourname.mod/Caliber/Own"", ""projectiles"": 1},
      {""id"": ""extref://footlong.base/AKM"", ""name"": ""AKM"", ""source"": ""game"", ""kind"": ""firearm"",
       ""calibers"": [""extref://footlong.base/RoundType_762""], ""fits"": [""extref://footlong.base/RC_AK""], ""listedCapacity"": 30, ""modes"": [""SemiAuto"", ""FullAuto""]},
      {""id"": ""extref://footlong.base/Breaky"", ""name"": ""break"", ""source"": ""game"", ""kind"": ""firearm"", ""action"": ""BreakAction"",
       ""calibers"": [""extref://footlong.base/RoundType_9""], ""fits"": [], ""modes"": [""Manual""]},
      {""id"": ""extref://footlong.base/Pumpy"", ""name"": ""pump"", ""source"": ""game"", ""kind"": ""firearm"", ""action"": ""PumpAction"",
       ""calibers"": [""extref://footlong.base/RoundType_762""], ""fits"": [""extref://footlong.base/RC_AK""], ""modes"": [""Manual""]},
      {""id"": ""extref://footlong.base/AKMag_30"", ""name"": ""ak30"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_AK"",
       ""calibers"": [""extref://footlong.base/RoundType_762""], ""capacity"": 30, ""container"": ""Magazine""},
      {""id"": ""extref://footlong.base/Round_762"", ""name"": ""762"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_762"", ""projectiles"": 1},
      {""id"": ""extref://yourname.conv/Item/Hot762"", ""name"": ""hot762"", ""source"": ""Conv"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_762"", ""projectiles"": 1},
      {""id"": ""extref://yourname.conv/Item/Unread762"", ""name"": ""unread"", ""source"": ""Conv"", ""kind"": ""round"", ""projectiles"": 1},
      {""id"": ""extref://yourname.conv/Item/AKMag40"", ""name"": ""ak40"", ""source"": ""Conv"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_AK"",
       ""calibers"": [""extref://footlong.base/RoundType_762""], ""capacity"": 40},
      {""id"": ""extref://yourname.conv/Item/LongRound"", ""name"": ""long"", ""source"": ""Conv"", ""kind"": ""round"", ""caliber"": ""extref://yourname.conv/Caliber/Long"", ""projectiles"": 1},
      {""id"": ""extref://footlong.base/Wheel357"", ""name"": ""revolver"", ""source"": ""game"", ""kind"": ""firearm"", ""class"": ""Revolver"", ""action"": ""DoubleActionRevolver"",
       ""calibers"": [""extref://footlong.base/RoundType_357"", ""extref://footlong.base/RoundType_38""], ""fits"": [""extref://footlong.base/RC_Speedloader_357""], ""modes"": [""Manual""]},
      {""id"": ""extref://footlong.base/Speedloader_357"", ""name"": ""speedloader"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_Speedloader_357"",
       ""calibers"": [""extref://footlong.base/RoundType_357"", ""extref://footlong.base/RoundType_38""], ""capacity"": 6, ""container"": ""Speedloader""},
      {""id"": ""extref://footlong.base/Round_357Magnum_JSP"", ""name"": ""357"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_357"", ""projectiles"": 1},
      {""id"": ""extref://footlong.base/Round_38Special_LRN"", ""name"": ""38"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_38"", ""projectiles"": 1},
      {""id"": ""extref://footlong.base/ClipBolt"", ""name"": ""clip bolt"", ""source"": ""game"", ""kind"": ""firearm"", ""class"": ""BoltActionFirearm"", ""action"": ""BoltAction"",
       ""calibers"": [""extref://footlong.base/RoundType_762R""], ""fits"": [""extref://footlong.base/RC_StripperClip_762R""], ""modes"": [""Manual""]},
      {""id"": ""extref://footlong.base/StripperClip_762R"", ""name"": ""clip"", ""source"": ""game"", ""kind"": ""magazine"", ""fit"": ""extref://footlong.base/RC_StripperClip_762R"",
       ""calibers"": [""extref://footlong.base/RoundType_762R""], ""capacity"": 5, ""container"": ""StripperClip""},
      {""id"": ""extref://footlong.base/Round_762R"", ""name"": ""762R"", ""source"": ""game"", ""kind"": ""round"", ""caliber"": ""extref://footlong.base/RoundType_762R"", ""projectiles"": 1},
      {""id"": ""extref://footlong.base/Crate"", ""name"": ""crate"", ""source"": ""game""}    ]}, ""complete"": true}";

    static ArmsCatalog c;

    static void Say(string what, object value) => Console.WriteLine(what + " " + value);

    static string Tail(ArmsCatalog.Entry e, string why) => e != null ? e.Id.Substring(e.Id.LastIndexOf('/') + 1) : "none: " + why;

    static ArmsCatalog.Entry E(string id) => c.Find(id, out _);

    static void Mag(string what, string gun, string[] own, string round = null)
    {
        var e = c.MagazineFor(E(gun), own, round != null ? E(round) : null, out string why);
        Say(what, Tail(e, why));
    }

    static void Round(string what, string item, string[] own)
    {
        var e = c.RoundFor(E(item), own, out string why);
        Say(what, Tail(e, why));
    }

    static void Gun(string what, string item, string[] own)
    {
        var e = c.GunFor(E(item), own, out string why);
        Say(what, Tail(e, why));
    }

    static int Main()
    {
        c = ArmsCatalog.FromJson(Listing);
        Say("count", c.Count);
        var none = new string[0];
        var sidearm = new[] { M + "Hot9", M + "Mag33" };
        var own = new[] { M + "OwnRound", M + "OwnMag", M + "OwnPistol" };

        // finding an item: a full ID, a game item's short ID, a mod item's last part, and a miss
        Say("find", Tail(c.Find("G17Gen3", out string w1), w1) + "," + Tail(c.Find(M + "Hot9", out string w2), w2) + ","
                    + Tail(c.Find("OwnMag", out string w3), w3) + "," + Tail(c.Find("Nope", out string w4), w4));
        Say("find-not-arm", Tail(c.Find("Crate", out string w5), w5));

        // magazines: the listed capacity first, never a clip; a 30-round rifle magazine, the plainest of two
        Mag("mag-g17", "G17Gen3", none);
        Mag("mag-g17-own", "G17Gen3", sidearm);
        Mag("mag-m4", "M4A1", none);
        Mag("mag-own-pistol", "OwnPistol", own);
        Mag("mag-own-pistol-game", "OwnPistol", none);
        Mag("mag-for-round", "G17Gen3", none, M + "Hot9");
        Mag("mag-not-gun", "GMag_17rd", none);
        Mag("mag-wrong-round", "M4A1", none, "Round_9_FMJ");

        // rounds: the package's, else the gun's default, the magazine's default, then the plainest; never a blank
        Round("round-g17", "G17Gen3", none);
        Round("round-g17-own", "G17Gen3", sidearm);
        Round("round-g17long", "G17Gen3Long", none);
        Round("round-mag", "GMag_10", none);
        Round("round-own", "OwnPistol", own);
        Round("round-own-none", "OwnPistol", none);
        Round("round-of-round", "Round_556", none);
        Round("round-loose", "Breaky", none);
        // a gun whose fits hold no box magazine, only a speedloader or a stripper clip: loose rounds it chambers
        Round("round-speedloader", "Wheel357", none);
        Round("round-clip", "ClipBolt", none);
        Mag("mag-speedloader", "Wheel357", none);
        Mag("mag-clip", "ClipBolt", none);
        // a mod revolver on the game's (no fit of its own), and the package's round of its caliber first
        Round("round-speedloader-own", "Wheel357", new[] { "extref://footlong.base/Round_38Special_LRN" });

        // guns: self-loading only, the package's first, for a round those whose default rounds hold it first
        Gun("gun-mag33", M + "Mag33", none);
        Gun("gun-mag30", "Mag_PM_30rd", none);
        Gun("gun-hot9", M + "Hot9", none);
        Gun("gun-fmj", "Round_9_FMJ", none);
        Gun("gun-own-round", "OwnRound", own);
        Gun("gun-own-mag", "OwnMag", none);
        Gun("gun-tube", "Tube", none);
        Gun("gun-of-gun", "M4A1", none);

        // a converted package with no gun: a round and a magazine of the game's caliber and fit get a game gun (the AKM: no
        // class and no action tag read, self-loading by its modes, the pump action left out), and a magazine and a round
        const string V = "extref://yourname.conv/Item/";
        var conv = new[] { V + "Hot762", V + "Unread762", V + "AKMag40", V + "LongRound" };
        Gun("conv-round-gun", V + "Hot762", conv);
        Mag("conv-round-mag", "AKM", conv, V + "Hot762");
        Mag("conv-round-mag-game", "AKM", new[] { V + "Hot762" }, V + "Hot762");
        Gun("conv-mag-gun", V + "AKMag40", conv);
        Round("conv-mag-round", V + "AKMag40", conv);
        // a round of a caliber of its own, and no gun for it in the package
        Gun("conv-own-round", V + "LongRound", conv);
        // a round whose caliber the listing could not read: none, then its template's
        Gun("conv-unread", V + "Unread762", conv);
        c.FromTemplate(E(V + "Unread762"), E("Round_762"));
        Gun("conv-unread-template", V + "Unread762", conv);

        // modes, capacity, and base velocity
        string why;
        Say("modes", c.HasMode(E("M4A1"), "auto", out _) + "," + c.HasMode(E("G17Gen3"), "auto", out _) + ","
                     + c.HasMode(E("G17Gen3"), "semi", out _) + "," + c.HasMode(E("Bolty"), "semi", out _));
        Say("mode-safe", c.HasMode(E("M4A1"), "safe", out why) + " " + why);
        Say("capacity", c.Capacity(E("Mag33"), out _) + "," + c.Capacity(E("GMag_17rd"), out _));
        Say("capacity-tube", c.Capacity(E("Tube"), out why) + " " + why);
        Say("velocity", c.BaseVelocity(E("Hot9"), out _) + "," + c.BaseVelocity(E("Round_9_FMJ"), out _));
        Say("velocity-none", c.BaseVelocity(E("Round_9_JHP"), out why) + " " + why);
        return 0;
    }
}
