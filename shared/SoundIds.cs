using Godot;

namespace Game.Shared;

/// <summary>
/// Id звуков: события, на которые в наборе <c>data/audio/sound_bank.tres</c> есть звук (<see cref="SoundDef.Id"/>).
/// В коде звук просят только этими константами, строк по месту нет. Новое событие: константа здесь, звук с тем же Id
/// в наборе, вызов <see cref="ISoundSink.Play"/> или <see cref="ISoundSink.PlayAt"/> у того, кто о событии знает.
/// </summary>
public static class SoundIds
{
    // ---------- Бой (звуки мира, PlayAt) ----------

    /// <summary>Меч героя попал по врагу.</summary>
    public static readonly StringName Hit = "hit";

    /// <summary>Критическое попадание любым оружием героя (вместо обычного звука попадания).</summary>
    public static readonly StringName HitCritical = "hit_critical";

    /// <summary>Стрела героя попала по врагу.</summary>
    public static readonly StringName ArrowHit = "arrow_hit";

    /// <summary>Магия героя (снаряд или удар по площади посоха) попала по врагу.</summary>
    public static readonly StringName MagicHit = "magic_hit";

    /// <summary>Лук героя выпустил стрелу.</summary>
    public static readonly StringName BowShot = "bow_shot";

    /// <summary>Посох героя выпустил снаряд или поставил удар по площади.</summary>
    public static readonly StringName MagicCast = "magic_cast";

    /// <summary>Щит героя принял удар.</summary>
    public static readonly StringName ShieldBlock = "shield_block";

    /// <summary>Щит героя пробит.</summary>
    public static readonly StringName ShieldBreak = "shield_break";

    /// <summary>Лучник начал перекат (шаг 13).</summary>
    public static readonly StringName DodgeRoll = "dodge_roll";

    /// <summary>Маг поднял барьер (шаг 13).</summary>
    public static readonly StringName BarrierRaise = "barrier_raise";

    /// <summary>Барьер принял удар и устоял (шаг 13).</summary>
    public static readonly StringName BarrierHit = "barrier_hit";

    /// <summary>Удар разбил барьер (шаг 13).</summary>
    public static readonly StringName BarrierBreak = "barrier_break";

    /// <summary>Урон по герою дошёл до здоровья.</summary>
    public static readonly StringName HeroHurt = "hero_hurt";

    /// <summary>Герой погиб.</summary>
    public static readonly StringName HeroDeath = "hero_death";

    /// <summary>Герой воскрес дополнительной жизнью.</summary>
    public static readonly StringName HeroRevive = "hero_revive";

    /// <summary>Враг умер.</summary>
    public static readonly StringName EnemyDeath = "enemy_death";

    /// <summary>Враг начал бросок рывка (усиленный воин, босс).</summary>
    public static readonly StringName EnemyDash = "enemy_dash";

    /// <summary>Герой применил способность (Q или E).</summary>
    public static readonly StringName AbilityCast = "ability_cast";

    // ---------- Добыча (звуки мира у героя) ----------

    public static readonly StringName Coin = "coin";

    /// <summary>Зелье здоровья или маны.</summary>
    public static readonly StringName Potion = "potion";

    /// <summary>Временное усиление.</summary>
    public static readonly StringName Buff = "buff";

    public static readonly StringName ItemPickup = "item_pickup";

    // ---------- Ход захода (звуки интерфейса, Play) ----------

    public static readonly StringName WaveStart = "wave_start";
    public static readonly StringName WaveCleared = "wave_cleared";
    public static readonly StringName Victory = "victory";
    public static readonly StringName Defeat = "defeat";

    /// <summary>Игрок выбрал способность в перерыве.</summary>
    public static readonly StringName AbilityChosen = "ability_chosen";

    /// <summary>Новый уровень героя.</summary>
    public static readonly StringName LevelUp = "level_up";

    // ---------- Комнаты бесконечного режима (шаг 14, звуки интерфейса, Play) ----------

    /// <summary>Выходы комнаты открылись (после зачистки и выбора способности); звучит с задержкой после зачистки.</summary>
    public static readonly StringName DoorsOpen = "doors_open";

    /// <summary>Герой в новой комнате, двери за ним закрылись.</summary>
    public static readonly StringName DoorsClose = "doors_close";

    /// <summary>Герой шагнул в открытую дверь: начался переход, экран уходит в черноту.</summary>
    public static readonly StringName RoomTransition = "room_transition";

    // ---------- Интерфейс ----------

    /// <summary>Нажатие кнопки; пример громкости ползунка «Звуки».</summary>
    public static readonly StringName UiClick = "ui_click";

    /// <summary>Курсор зашёл на кнопку.</summary>
    public static readonly StringName UiHover = "ui_hover";

    public static readonly StringName ShopBuy = "shop_buy";
    public static readonly StringName ShopSell = "shop_sell";

    /// <summary>Предмет переложен в лагере: надет, снят, переставлен в рюкзаке.</summary>
    public static readonly StringName ItemMove = "item_move";

    // ---------- Музыка ----------

    /// <summary>Фон главного меню и лагеря (один трек: переход между ними его не перезапускает).</summary>
    public static readonly StringName MusicMenu = "music_menu";

    public static readonly StringName MusicBattle = "music_battle";
    public static readonly StringName MusicBoss = "music_boss";
}
