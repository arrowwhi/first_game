using Godot;

namespace Game.Hud;

/// <summary>
/// Виджет HUD: чёрный слой на весь экран для перехода между комнатами (шаг 14). Только показывает: когда темнеть и за
/// сколько секунд, говорит презентер (HudRoot) по просьбе потока комнат. Щелчков не ловит никогда (mouse_filter = Ignore):
/// под ним нет кнопок, которые надо закрыть, а ввод героя на переходе блокирует сам поток.
/// Прозрачный слой скрыт (Visible = false) и ничего не рисует.
/// </summary>
/// <remarks>
/// Плавное затемнение идёт твином. HUD работает и на паузе дерева (process_mode Always), а твин поставлен на
/// <see cref="Tween.TweenPauseMode.Stop"/>: на паузе затемнение стоит вместе с игрой и продолжается после неё.
/// </remarks>
public partial class ScreenFade : ColorRect
{
    // Идущее плавное затемнение; null — сейчас ничего не меняется.
    private Tween? _tween;
    // К какой непрозрачности идёт твин.
    private float _target;

    /// <summary>Непрозрачность слоя: 0 — экран виден, 1 — полностью чёрный. Для проверок скриптом.</summary>
    public float Alpha => Color.A;

    /// <summary>Идёт плавное затемнение или его снятие.</summary>
    public bool IsFading => _tween != null && _tween.IsValid() && _tween.IsRunning();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAlpha(0f);
    }

    /// <summary>
    /// Затемнить экран (<paramref name="toBlack"/> == true) или снять затемнение за <paramref name="seconds"/> с от текущей
    /// непрозрачности. 0 с и меньше — сразу. Новый вызов отменяет незаконченный прежний.
    /// </summary>
    public void FadeTo(bool toBlack, float seconds)
    {
        StopTween();
        float target = toBlack ? 1f : 0f;

        // !(seconds > 0f) — и для NaN: такое время считаем нулём, как отрицательное.
        if (!(seconds > 0f) || Mathf.IsEqualApprox(Alpha, target))
        {
            SetAlpha(target);
            return;
        }

        Visible = true;
        _target = target;
        _tween = CreateTween();
        _tween.SetPauseMode(Tween.TweenPauseMode.Stop);
        // "color:a" — путь к составляющей свойства: твин меняет только альфу цвета, как поле структуры в C++.
        _tween.TweenProperty(this, "color:a", target, seconds);
        _tween.Finished += OnTweenFinished;
    }

    /// <summary>Сразу убирает затемнение: экран виден, твина нет.</summary>
    public void Clear()
    {
        StopTween();
        SetAlpha(0f);
    }

    private void OnTweenFinished()
    {
        _tween = null;
        // Твин мог остановиться на значении с погрешностью float: доводим до цели и прячем прозрачный слой.
        SetAlpha(_target);
    }

    private void StopTween()
    {
        if (_tween != null && _tween.IsValid())
            _tween.Kill();
        _tween = null;
    }

    private void SetAlpha(float alpha)
    {
        Color = new Color(Color, alpha);
        Visible = alpha > 0f;
    }
}
