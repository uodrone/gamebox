// Все числа игры собраны здесь. Источник значений — раздел 14 соло-ТЗ.
// «из оригинала» — найдено в оригинальной игре, «допущение» — выбрано нами.

export const STAGE_W = 1184;           // сцена вдвое больше оригинала (592 × 320): мальчики на экране мельче
export const STAGE_H = 640;
export const UI_BASE_W = 592;          // ширина, под которую рассчитаны размеры интерфейса

export const TICKS_PER_SEC = 60;       // фиксированный шаг симуляции
export const BEHAVIOR_TICKS = 6;       // шаг поведения мальчика = 0,1 с (допущение)
export const SNOWBALL_TICKS = 3;       // шаг снежка = 0,05 с (допущение)
export const CHARGE_TICKS = 5;         // +1 к силе за 5 тиков (из оригинала)
export const MAX_POWER = 8;            // сила броска 0–8 (из оригинала)
export const MAX_SNOWBALLS = 10;       // снежков на экране у каждой стороны (из оригинала)

export const SNOWBALL_SPEED_X = 40;    // смещение за шаг снежка (в оригинале 20, умножено на 2 вместе со сценой)
export const SNOWBALL_SPEED_Y = 20;
export const RANGE_PER_POWER = 2;      // дальность в шагах = сила * 2 (из оригинала)

export const PLAYER_BOYS = 3;
export const PLAYER_HITS_TO_FALL = 2;  // мальчик игрока выбывает со 2-го попадания
export const ENEMY_HITS_TO_FALL = 3;   // мальчик компьютера — с 3-го
export const FINAL_ROUND = 20;
export const ENEMY_BASE = 2;           // в раунде N у компьютера 2 + N мальчиков

export const SCORE_ENEMY_DOWN = 10;
export const SCORE_PLAYER_DOWN = -5;

// Длительности состояний в шагах поведения
export const PLAYER_DAZE_STEPS = 75;   // 25 циклов по 3 шага (допущение по оригиналу)
export const PLAYER_THROW_STEPS = 3;   // анимация броска (допущение)
export const ENEMY_OW_STEPS = 10;
export const ENEMY_DOWN_STEPS = 25;
export const ENEMY_GETUP_OW_STEPS = 5;
export const ENEMY_RECOVER_STEPS = 5;
export const ENEMY_WINDUP_STEPS = 5;
export const ENEMY_TOSS_STEPS = 5;

// Геометрия
export const BOY_HALF_W = 13;
export const BOY_H = 38;
export const BALL_HALF = 6;
export const HAND_HEIGHT = 22;         // снежок вылетает на этой высоте над ногами
export const EDGE_MARGIN = 80;         // у левого и верхнего краёв компьютерные мальчики разворачиваются
export const WALK_A = [4, 2];          // шаги ходьбы компьютерных мальчиков (в оригинале (2,1) и (1,2), умножено на 2)
export const WALK_B = [2, 4];
export const EDGE_TURN_X = [8, 2];     // разворот у левого края
export const EDGE_TURN_Y = [2, 8];     // разворот у верхнего края

export const PLAYER_START = [
  { x: 900, y: 470 },
  { x: 1010, y: 540 },
  { x: 1090, y: 400 },
];

// Границы поля для мальчиков игрока и расстановки компьютера
export const PLAYER_Y_MIN = 70;
export const PLAYER_Y_MAX = STAGE_H - 16;
export const SPAWN_Y_MIN = 90;
export const SPAWN_Y_MAX = STAGE_H - 70;

// Препятствия. Размеры — полуоси эллипса следа на земле; снежок, попавший в него, гаснет.
export const FORT_RX = 54;             // снежная крепость по центру каждой стороны
export const FORT_RY = 17;
export const FORTS = [
  { x: 400, y: 230 },                  // сторона компьютера
  { x: 800, y: 450 },                  // сторона игрока
];
export const BIG_TREES = [             // большие новогодние ёлки по углам поля
  { x: 1110, y: 160 },
  { x: 74, y: 600 },
];
export const BIG_TREE_RX = 16;
export const BIG_TREE_RY = 7;
export const TREE_RX = 10;             // небольшие ёлки в случайных местах
export const TREE_RY = 5;
export const TREES_PER_ROUND = 4;      // по две на каждую сторону
export const BODY_PAD_X = 12;          // запас вокруг препятствия для тела мальчика
export const BODY_PAD_Y = 7;

// ---------- Дуэль (игра с другом, FR-2 ТЗ платформы) ----------
// Симметричная дуэль 3 на 3: у каждой стороны по три мальчика с правилами мальчика игрока
// (оглушение после первого попадания, выбывание после второго). Серия до двух побед.
export const DUEL_BOYS = 3;
export const DUEL_WINS_TO_MATCH = 2;
export const DUEL_ROUND_MAX_TICKS = 60 * 180; // ничья по времени через 3 минуты (допущение)
// Стартовые позиции второй стороны — центральная симметрия позиций игрока.
export const DUEL_E_START = [
  { x: 284, y: 170 },
  { x: 174, y: 100 },
  { x: 94, y: 240 },
];
export const DUEL_E_X_MIN = 20;        // левая граница для мальчиков второй стороны
export const DUEL_MAX_ROUNDS = 5;      // после стольких раундов серия заканчивается в любом случае
export const DUEL_E_Y_MAX = STAGE_H - 60;
