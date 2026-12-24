using Godot;

namespace Game.Player;

/// <summary>
/// Модель героя: корень сцены-обёртки <c>features/player/models/&lt;модель&gt;_model.tscn</c>. Сцена наследует .glb
/// персонажа KayKit (рыцарь, разбойник, маг): скелет <c>Rig/Skeleton3D</c> и <c>AnimationPlayer</c> с 76 клипами
/// у всех одинаковые, поэтому дерево анимаций героя работает на любой из них. Встроенные пропы (мечи, ножи, книги,
/// посох) скрыты в самой сцене переопределением <c>visible = false</c>, сама модель не правится.
/// Скрипт только описывает, куда герой кладёт оружие и где щит: пути пишет редактор в .tscn.
/// Какую модель носит герой, задают данные класса (<c>HeroClassDef.Model</c>), ставит её <see cref="Hero.SetupModel"/>.
/// </summary>
// Один скрипт на три сцены-обёртки (CLAUDE.md, «Имена», п. 1): у них нет своего поведения, только пути.
public partial class HeroModel : Node3D
{
    /// <summary>
    /// Куда кладутся модели оружия: узел под костью <c>handslot_r</c>. Его поворот и сдвиг — хват правой руки
    /// пропов KayKit (как у встроенного меча <c>Knight.glb</c>), одинаковый у всех моделей пака.
    /// </summary>
    [Export] private Node3D _weaponHold = null!;

    /// <summary>
    /// Меш щита в левой руке (под костью <c>handslot_l</c>): виден, пока щит доступен (<see cref="Shield"/>).
    /// У рыцаря — встроенный <c>Round_Shield</c>, у остальных — тот же проп <c>shield_round.gltf</c>. Можно не задавать.
    /// </summary>
    [Export] private Node3D? _shield;

    /// <summary>Куда кладутся модели оружия.</summary>
    public Node3D WeaponHold => _weaponHold;

    /// <summary>Меш щита в левой руке; null — щита у модели нет.</summary>
    public Node3D? ShieldModel => _shield;
}
