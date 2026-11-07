namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Все числа игры — зеркало config.js (источник значений: раздел 14 соло-ТЗ).</summary>
public sealed class SnowCraftConfig
{
    public const int StageW = 1184;
    public const int StageH = 640;
    public const int UiBaseW = 592;

    public const int TicksPerSec = 60;
    public const int BehaviorTicks = 6;
    public const int SnowballTicks = 3;
    public const int ChargeTicks = 5;
    public const int MaxPower = 8;
    public const int MaxSnowballs = 10;

    public const int SnowballSpeedX = 40;
    public const int SnowballSpeedY = 20;
    public const int RangePerPower = 2;

    public const int PlayerBoys = 3;
    public const int PlayerHitsToFall = 2;
    public const int EnemyHitsToFall = 3;
    public const int FinalRound = 20;
    public const int EnemyBase = 2;

    public const int ScoreEnemyDown = 10;
    public const int ScorePlayerDown = -5;

    // Длительности состояний в шагах поведения
    public const int PlayerDazeSteps = 75;
    public const int PlayerThrowSteps = 3;
    public const int EnemyOwSteps = 10;
    public const int EnemyDownSteps = 25;
    public const int EnemyGetupOwSteps = 5;
    public const int EnemyRecoverSteps = 5;
    public const int EnemyWindupSteps = 5;
    public const int EnemyTossSteps = 5;

    // Геометрия
    public const int BoyHalfW = 13;
    public const int BoyH = 38;
    public const int BallHalf = 6;
    public const int HandHeight = 22;
    public const int EdgeMargin = 80;
    public static readonly StagePoint WalkA = new(4, 2);
    public static readonly StagePoint WalkB = new(2, 4);
    public static readonly StagePoint EdgeTurnX = new(8, 2);
    public static readonly StagePoint EdgeTurnY = new(2, 8);

    public static readonly StagePoint[] PlayerStart = [new(900, 470), new(1010, 540), new(1090, 400)];

    public const int PlayerYMin = 70;
    public const int PlayerYMax = StageH - 16;
    public const int SpawnYMin = 90;
    public const int SpawnYMax = StageH - 70;

    // Препятствия
    public const int FortRx = 54;
    public const int FortRy = 17;
    public static readonly StagePoint[] Forts = [new(400, 230), new(800, 450)];
    public static readonly StagePoint[] BigTrees = [new(1110, 160), new(74, 600)];
    public const int BigTreeRx = 16;
    public const int BigTreeRy = 7;
    public const int TreeRx = 10;
    public const int TreeRy = 5;
    public const int TreesPerRound = 4;
    public const int BodyPadX = 12;
    public const int BodyPadY = 7;

    // Дуэль (FR-2 ТЗ платформы)
    public const int DuelBoys = 3;
    public const int DuelWinsToMatch = 2;
    public const int DuelRoundMaxTicks = 60 * 180;
    public static readonly StagePoint[] DuelEStart = [new(284, 170), new(174, 100), new(94, 240)];
    public const int DuelEXMin = 20;
    public const int DuelMaxRounds = 5;
    public const int DuelEYMax = StageH - 60;
}
