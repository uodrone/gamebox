-- База GameBoxServer (ТЗ 11). Связь с Identity — только по player_id (claim sub); объединений между базами нет.

-- Игрок: ссылка на аккаунт Identity и кеш ника. Гости сюда не попадают.
CREATE TABLE players (
    player_id   text        PRIMARY KEY,
    nick        text        NOT NULL,
    created_at  timestamptz NOT NULL DEFAULT now(),
    updated_at  timestamptz NOT NULL DEFAULT now()
);

-- Лог ввода забега: seed + сжатый лог (тик, действие), по которому результат воспроизводится.
CREATE TABLE input_logs (
    id            uuid        PRIMARY KEY,
    game          text        NOT NULL,
    mode          text        NOT NULL,
    player_id     text        NOT NULL,
    seed          bigint      NOT NULL,
    end_tick      integer     NOT NULL,
    game_version  integer     NOT NULL,
    entries       integer     NOT NULL,
    claimed_score integer     NOT NULL,
    log           bytea       NOT NULL,
    created_at    timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_input_logs_player ON input_logs (player_id, created_at DESC);

-- Матч: итог фиксирует сам сервер.
CREATE TABLE matches (
    id             uuid        PRIMARY KEY,
    game           text        NOT NULL,
    mode           text        NOT NULL,
    room_code      text        NOT NULL,
    winner_seat    smallint,
    scores         integer[]   NOT NULL,
    duration_ticks integer     NOT NULL,
    game_version   text        NOT NULL,
    ranked         boolean     NOT NULL,
    finished_at    timestamptz NOT NULL
);
CREATE INDEX ix_matches_finished ON matches (game, mode, finished_at DESC);

CREATE TABLE match_players (
    match_id  uuid     NOT NULL REFERENCES matches (id) ON DELETE CASCADE,
    seat      smallint NOT NULL,
    player_id text     NOT NULL,
    nick      text     NOT NULL,
    is_guest  boolean  NOT NULL,
    PRIMARY KEY (match_id, seat)
);
CREATE INDEX ix_match_players_player ON match_players (player_id);

-- Запись таблицы лидеров: одна на игрока в игре, режиме и сезоне.
-- Ранжирование: value по убыванию, при равенстве выше тот, кто достиг значения раньше (achieved_at).
CREATE TABLE leaderboard_entries (
    game        text        NOT NULL,
    mode        text        NOT NULL,
    season      text        NOT NULL,
    player_id   text        NOT NULL REFERENCES players (player_id),
    value       bigint      NOT NULL,
    achieved_at timestamptz NOT NULL,
    log_id      uuid        REFERENCES input_logs (id),
    match_id    uuid        REFERENCES matches (id),
    PRIMARY KEY (game, mode, season, player_id)
);
CREATE INDEX ix_leaderboard_rank ON leaderboard_entries (game, mode, season, value DESC, achieved_at ASC);
