using GamePlayer = Virial.Game.Player;
using Virial.Runtime;
using Virial.Events.Player;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial;
using Nebula.Game;

namespace Consenter;

/// <summary>
/// 同意レースモードのゲームで生成されるモジュールです。
/// </summary>
public interface IGameModeConsenterLace : IGameModeModule
{
}

[NebulaPreprocess(PreprocessPhase.PostLoadAddons)]
public class ConsenterLaceGameMode : AbstractModuleContainer, IModule, IGameModeConsenterLace, IGameOperator
{
    static public GameModeDefinition Definition { get; private set; } = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        Definition = preprocessor.RegisterGameMode("gamemode.consenterLace", 0, typeof(IGameModeConsenterLace), () => new ConsenterLaceAllocator(), true);
        preprocessor.DIManager.RegisterContainer(() => new ConsenterLaceGameMode());
    }

    private float GameStartTime { get; set; } // ゲームが開始された時間
    private float ElapsedTime => Time.time - GameStartTime; // ゲームの経過時間
    private bool IsGameEnd { get; set; } = false; // ゲーム終了が確定してる場合true

    bool IGameModeModule.AllowSpecialGameEnd => false;
    bool IGameModeModule.CanGetTitle => false;
    bool IGameModeModule.AllowPerks => false;

    public ConsenterLaceGameMode()
    {
        this.RegisterPermanently();
    }

    public static readonly RemoteProcess RpcPlaySE = new("PlaySEConsenterLace",
    (_) => NebulaAsset.PlayNamedLoopSE(NebulaAudioClip.AeroGuesserCountdown, "consenterLace", volume:0.4f));

    void OnGameStart(GameStartEvent ev)
    {
        GameStartTime = Time.time;
        IsGameEnd = false;

        HudManager.Instance.Chat.gameObject.SetActive(true); // 同意レースモードでは常にチャットボタンが使える。
        RpcPlaySE.Invoke();

        if (NebulaAPI.CurrentGame?.LocalPlayer is { } localPlayer) localPlayer.AttachAbility(new NoMeetingAbility(localPlayer)); // ボタン/通報不可
    }

    void OnCheckEmergencyButton(CheckCanPushEmergencyButtonEvent ev) => ev.DenyButton(null);

    void OnUpdate(GameUpdateEvent ev)
    {
        if (IsGameEnd) return; // 終了が確定してるならこれ以上進ませない

        foreach (var player in GamePlayer.AllPlayers)
        {
            if (player.Tasks.IsCompletedCurrentTasks)
            {
                EndGame();
                IsGameEnd = true;
            }
        }
    }
    
    void OnRoleInfo(PlayerCheckRoleInfoVisibilityLocalEvent ev)
    {
        ev.CanSeeAll = true;
    }

    static private readonly UnityEngine.Color[] RankColor = [new(1f, 196f / 255f, 0f), new(170f / 255f, 180f / 255f, 186f / 255f), new(193f / 255f, 119f / 255f, 31f / 255f)];

    // リアルタイムで順位をタスクテキストに表示します。
    // タスクの完了数が多い人が上になり、3位まで表示されます。
    void OnUpdateTaskText(PlayerTaskTextLocalEvent ev)
    {
        var players = GamePlayer.AllPlayers.OrderByDescending(player => player.Tasks.CurrentCompleted).Take(3).ToArray();

        ev.AppendText("<br>");

        for (int i = 0; i < 3; i++)
        {
            if (i >= players.Length)
            {
                ev.AppendText($"<b>{i + 1}位  ---</b>");
                continue;
            }

            var player = players[i];
            var color = RankColor[i];

            ev.AppendText("<b>" + Language.Translate($"aeroGuesser.rank.{i + 1}") + $" {player.Name} : {player.Tasks.CurrentCompleted}/{player.Tasks.CurrentTasks}".Color(color) + "</b>");
        }
    }

    // 同意ノルマを終えてるプレイヤーを勝者にしてゲームを終了します。
    private void EndGame()
    {
        int winnersMask = 0;

        foreach (var player in GamePlayer.AllPlayers)
        {
            if (player.Tasks.IsCompletedCurrentTasks) winnersMask |= 1 << player.PlayerId;
        }

        NebulaGameManager.Instance?.RpcInvokeForciblyWin(NebulaGameEnd.GameEnd, winnersMask);
    }

    string? IGameModeModule.GetAlternativePlayerStatusText()
    {
        var players = GamePlayer.AllPlayers;
        if (players.Count() == 0) return "";

        StringBuilder sb = new();

        foreach (var player in players)
        {
            if (player.Tasks.IsCompletedCurrentTasks)
            {
                sb.AppendLine(player.Name.Color(RankColor[1]));
            }
            else
            {
                sb.AppendLine(player.Name);
            }
        }

        return sb.ToString();
    }

    string? IGameModeModule.GetAlternativeWinOrLoseText()
    {
        return GetElapsedTimeText(); // 秒数を表示
    }

    /// <summary>
    /// 現在のタイムをstringとして返します。
    /// </summary>
    private string GetElapsedTimeText()
    {
        int seconds = (int)ElapsedTime;
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    /// <summary>
    /// 通報ボタンを持たせず、緊急会議も開けないようにするアビリティです。
    /// </summary>
    private class NoMeetingAbility : AbstractPlayerAbility, IPlayerAbility
    {
        public NoMeetingAbility(GamePlayer player) : base(player) { }

        bool IPlayerAbility.HasReportButton => false;
        bool IPlayerAbility.CanReport => false;
        bool IPlayerAbility.BlockCallingEmergencyMeeting => true;
    }
}