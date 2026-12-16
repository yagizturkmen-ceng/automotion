using AutoMotion.Expansions;
using AutoMotion.Models;
using AutoMotion.Services;
using System.IO;

namespace AutoMotion.Tests;

// Not: Traffic/Economy eklentileri DateTime.Now tabanlı zamanlayıcılar kullanır (bkz.
// SpawnInterval/PayoutInterval) ve zaman enjekte edilebilir değil. Bu yüzden testler saatin
// henüz dolmadığı ("hemen Enable sonrası") güvenli/deterministik davranışlara odaklanır;
// gerçek 5-10sn'lik bekleme gerektiren spawn/payout senaryoları burada test edilmez.
public class ExpansionTests
{
    [Fact]
    public void TrafficExpansion_Disabled_Update_DoesNotSpawnVehicles()
    {
        var core = new GameCore();
        var expansion = new TrafficExpansion();

        expansion.Tick(core, gameTime: 0, canvasWidth: 800, canvasHeight: 600);

        Assert.Empty(core.AutoMotions);
    }

    [Fact]
    public void TrafficExpansion_EnabledThenImmediateUpdate_DoesNotSpawnBeforeIntervalElapses()
    {
        var core = new GameCore();
        var expansion = new TrafficExpansion();

        expansion.Enable(core);
        expansion.Tick(core, gameTime: 0, canvasWidth: 800, canvasHeight: 600);

        Assert.Empty(core.AutoMotions);
    }

    [Fact]
    public void TrafficExpansion_Disable_IsIdempotentAndLeavesNoOrphanState()
    {
        var core = new GameCore();
        var expansion = new TrafficExpansion();

        expansion.Enable(core);
        expansion.Disable(core);
        expansion.Disable(core); // ikinci kapatma no-op olmalı, hata fırlatmamalı

        Assert.False(expansion.IsEnabled);
        Assert.Empty(core.AutoMotions);
    }

    [Fact]
    public void EconomyExpansion_EnabledThenImmediateUpdate_DoesNotPayoutBeforeIntervalElapses()
    {
        var core = new GameCore();
        core.AddAutoMotion(new Vehicle(0, 0, "car"));
        int startingMoney = core.GameData.Money;
        var expansion = new EconomyExpansion();

        expansion.Enable(core);
        expansion.Tick(core, gameTime: 0, canvasWidth: 800, canvasHeight: 600);

        Assert.Equal(startingMoney, core.GameData.Money);
    }

    [Fact]
    public void EconomyExpansion_Disabled_Update_DoesNotPayout()
    {
        var core = new GameCore();
        core.AddAutoMotion(new Vehicle(0, 0, "car"));
        int startingMoney = core.GameData.Money;
        var expansion = new EconomyExpansion();

        expansion.Tick(core, gameTime: 0, canvasWidth: 800, canvasHeight: 600);

        Assert.Equal(startingMoney, core.GameData.Money);
    }

    [Fact]
    public void Expansion_StatusIconAndLabel_ReflectEnabledState()
    {
        // Etiket artık yerelleştirilmiş (eskiden sabit "Açık"/"Kapalı" idi - İngilizce arayüzde
        // eklenti listesi Türkçe kalıyordu). Testler arası paylaşılan Loc durumuna bağımlı
        // olmamak için beklenen değer de aynı anahtardan okunuyor; ayrıca iki durumun FARKLI
        // metin ürettiği doğrulanıyor.
        Assert.NotEqual(AutoMotion.Services.Loc.T("ui.state_on"), AutoMotion.Services.Loc.T("ui.state_off"));

        var core = new GameCore();
        var expansion = new EconomyExpansion();

        Assert.Equal("⚪", expansion.StatusIcon);
        Assert.Equal(AutoMotion.Services.Loc.T("ui.state_off"), expansion.StatusLabel);

        expansion.Enable(core);

        Assert.Equal("🟢", expansion.StatusIcon);
        Assert.Equal(AutoMotion.Services.Loc.T("ui.state_on"), expansion.StatusLabel);
    }

    [Fact]
    public void MissionExpansion_LeavesReservedVehiclesAlone()
    {
        var core = new GameCore();
        var carrier = new Vehicle(100, 100, "car") { HasCargo = true, TargetX = 5, TargetY = 5 };
        core.AddAutoMotion(carrier);
        var mission = new MissionExpansion { IsReserved = v => v == carrier };

        mission.Enable(core);
        mission.StartNewMission(core, 800, 600);
        mission.Tick(core, gameTime: 0, canvasWidth: 800, canvasHeight: 600);

        Assert.True(carrier.HasCargo);
        Assert.Equal(5, carrier.TargetX);
        Assert.Equal(5, carrier.TargetY);
    }

    [Fact]
    public void ExternalPlugins_LoadFromDll_BrokenDllAndCrashingPluginDoNotStopTheGame()
    {
        string dir = Path.Combine(Path.GetTempPath(), "am-plugins-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "broken.dll"), "not a dll");
            string pluginDll = typeof(CrashingTestPlugin).Assembly.Location;
            Assert.Empty(PluginLoader.Unapproved(new[] { pluginDll }, new List<string> { PluginLoader.Fingerprint(pluginDll) }));

            var result = PluginLoader.Load(PluginLoader.FindDlls(dir).Append(pluginDll));
            Assert.Single(result.Errors);

            var core = new GameCore();
            var manager = new ExpansionManager();
            foreach (var plugin in result.Loaded) manager.RegisterExternal(plugin);
            Exception? failure = null;
            manager.PluginFailed += (_, ex) => failure = ex;

            manager.ToggleExpansion("test.crash", core);
            manager.ToggleExpansion("test.good", core);
            manager.UpdateAll(core, 0, 800, 600);

            Assert.IsType<InvalidOperationException>(failure);
            Assert.False(manager.Expansions.Single(e => e.Id == "test.crash").IsEnabled);
            Assert.True(manager.Expansions.Single(e => e.Id == "test.good").IsEnabled);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}

public class GoodTestPlugin : Expansion
{
    public GoodTestPlugin() : base("test.good", "Good", "", "") { }
}

public class CrashingTestPlugin : Expansion
{
    public CrashingTestPlugin() : base("test.crash", "Crash", "", "") { }
    protected override void OnUpdate(GameCore gameCore, int gameTime, double canvasWidth, double canvasHeight)
        => throw new InvalidOperationException("boom");
}
