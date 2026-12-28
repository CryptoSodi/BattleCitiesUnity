using BattleCities.Core;
using Newtonsoft.Json;

internal static class CompeteFixture
{
    internal static void Write(string mapPath, string outputPath)
    {
        var map = JsonConvert.DeserializeObject<MapData>(File.ReadAllText(mapPath));
        var battle = new BattleSimulation(map);
        battle.ConfigureMultiplayer(BattleMode.TeamBattle);
        var recorder = new ReplayRecorder(battle, map, "local-compete");
        for (int i = 0; i < 4; i++) battle.SetParticipant(i, true);
        battle.BeginMatch();
        var commands = new Dictionary<int,Command>();
        var frames = new List<int[]>();
        while (!recorder.Finished)
        {
            for (int i = 0; i < 4; i++) commands[i] = battle.PilotCommand(i);
            recorder.BeforeStep(default, commands);
            battle.StepMultiplayer(commands);
            recorder.AfterStep();
            if (battle.Tick % 30 == 0 || recorder.Finished) frames.Add(battle.CompeteFrame());
        }
        if (recorder.Error != null || recorder.Data.completion != "completed")
            throw new InvalidDataException("Incomplete Compete fixture " + recorder.Error);
        File.WriteAllText(outputPath, ReplayJson.Write(new { replay = recorder.Data, frames }));
    }
}
