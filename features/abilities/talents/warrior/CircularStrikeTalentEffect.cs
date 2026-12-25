using Game.Core.Combat;
using Game.Weapons;
using Godot;

namespace Game.Abilities;

/// <summary>
/// Круговой удар (<see cref="CircularStrikeTalentDef"/>): считает взмахи (<see cref="SwingCounter"/>) и ставит удар
/// оружием вокруг героя вдобавок к самому взмаху. Счёт общий на оба слота. Радиус и номер взмаха меняют «Длинная
/// рука» и «Ураган» через числа узла, отброс добавляет <see cref="StrikeKnockbackTalentEffect"/>.
/// </summary>
public sealed class CircularStrikeTalentEffect : TalentEffect
{
    private readonly CircularStrikeTalentDef _def;
    private readonly SwingCounter _counter = new();

    public CircularStrikeTalentEffect(CircularStrikeTalentDef def)
    {
        _def = def;
    }

    /// <summary>Сколько взмахов сделано к следующему круговому.</summary>
    public int SwingCount => _counter.Count;

    protected override void OnEnabled()
    {
        _counter.Reset();
        Context.Events.MeleeSwung += OnMeleeSwung;
    }

    protected override void OnDisabled() => Context.Events.MeleeSwung -= OnMeleeSwung;

    private void OnMeleeSwung(MeleeWeapon weapon)
    {
        int every = Mathf.Max(Mathf.RoundToInt(Value(CircularStrikeTalentDef.EverySwing)), 1);
        if (!_counter.Swing(every))
            return;
        if (_def.StrikeScene == null)
        {
            GD.PushError($"Талант {Values.Node.Id}: не задана сцена удара (StrikeScene).");
            return;
        }

        weapon.PlaceCircularStrike(_def.StrikeScene, Value(CircularStrikeTalentDef.Radius), Value(CircularStrikeTalentDef.Damage));
    }

    protected override void OnTick(float dt)
    {
        // Время идёт только без атаки: пока меч в замахе, счёт держится.
        if (Context.Hero.Weapon is MeleeWeapon { IsBusy: true })
            _counter.KeepAlive();
        else
            _counter.Idle(dt, Value(CircularStrikeTalentDef.ResetTime));
    }
}
