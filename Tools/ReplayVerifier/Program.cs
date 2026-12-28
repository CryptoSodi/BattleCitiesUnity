using BattleCities.Core;
using BattleCities.Tests;
using Newtonsoft.Json.Linq;

try
{
    if(args.Length==3&&args[0]=="--compete-fixture")
    {CompeteFixture.Write(args[1],args[2]);return 0;}
    if(args.Length==3&&args[0]=="--registry")
    {RankedVerifier.Export(args[1],args[2]);return 0;}
    if(args.Length==2&&args[0]=="--ranked")
    {Console.WriteLine(ReplayJson.Write(RankedVerifier.Verify(args[1])));return 0;}
    if(args.Length==4&&args[0]=="--ranked-fixture")
    {RankedVerifier.Fixture(args[1],uint.Parse(args[2]),args[3]);return 0;}
    if(args.Length==1&&args[0]=="--self-test")
    {ReplayChecks.Run();TankStatsChecks.Run();Console.WriteLine("Replay verification tests passed.");return 0;}
    if(args.Length==2&&args[0]=="--fixture")
    {File.WriteAllText(args[1],ReplayJson.Write(ReplayChecks.Fixture()));Console.WriteLine("Fixture written.");return 0;}
    if(args.Length!=1){Console.Error.WriteLine("Usage: ReplayVerifier <replay.json> | --self-test | --fixture <file>");return 2;}
    var info=new FileInfo(args[0]);
    if(info.Length>BattleReplay.MaxBytes+512*1024)throw new FormatException("Replay file too large.");
    var token=JObject.Parse(File.ReadAllText(args[0]));
    var data=ReplayJson.Read((token["replay"]??token).ToString());
    var player=new ReplayPlayer(data);
    var frames = data.mode=="2v2" ? token["frames"]?.ToObject<int[][]>() : null;
    int sample = 0;
    while(!player.Complete&&player.Error==null)
    {
        player.Step();
        if(frames!=null && (player.Simulation.Tick%30==0 || player.Complete))
        {
            if(sample>=frames.Length || !player.Simulation.CompeteFrame().SequenceEqual(frames[sample++]))
                throw new FormatException("Compete review frame differs from simulation at tick "+player.Simulation.Tick);
        }
    }
    if(frames!=null && sample!=frames.Length)throw new FormatException("Extra review frames");
    Console.WriteLine(ReplayJson.Write(new {reproduced=player.Complete,error=player.Error,simulationVersion=data.simulationVersion,
        result=ReplayResult.From(player.Simulation),competitiveApproval=false,
        enemyPlayerKills=data.mode=="2v2"?player.Simulation.ResultStats.Select(x=>x.EnemyPlayerKills).ToArray():null,
        reason="Reproduction only. Independently validate approved content, session, input legitimacy, and economy event receipts."}));
    return player.Complete?0:1;
}
catch(Exception error){Console.WriteLine(ReplayJson.Write(new{reproduced=false,error=error.Message}));return 1;}
