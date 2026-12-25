if (args is not ["--atlas", var backup, var gameIndex])
    throw new ArgumentException("Usage: --atlas <backup.zip> <game index>");
AtlasFogChecks.Run(backup, gameIndex);
if (Environment.GetEnvironmentVariable("REDUX_TEST_PROFILE") is string profile)
{
    PoeRedux.Services.AppSettings.FilePath = profile;
    var settings = PoeRedux.Services.AppSettings.Load();
    var patches = PoeRedux.Patches.PatchCatalog.Create(settings.Game);
    var saved = settings.For(settings.Game);
    saved.ApplyTo(patches);
    Console.WriteLine($"Loaded {settings.Game}, fog {patches.OfType<PoeRedux.Patches.AtlasFog>().Single().OpacityPercent}%, selected {string.Join(",",saved.Selected)}");
    if (!saved.Selected.All(id => patches.Any(p => p.Id == id)))
        throw new Exception("Missing selected patch");
}
