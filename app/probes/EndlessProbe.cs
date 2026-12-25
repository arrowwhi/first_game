using Godot;

namespace Game.App;

/// <summary>
/// Проба сценариев бесконечного режима (checks/run/endless_rooms.gd): читает рекорд профиля <see cref="Session"/>
/// (<c>HeroProfile.EndlessBest</c>) — объект Core из GDScript не виден. Не автозагрузка и ни в одной сцене не стоит:
/// сценарий создаёт её сам.
/// </summary>
public partial class EndlessProbe : RefCounted
{
    /// <summary>Рекорд бесконечного режима в профиле Session: наибольшее число комнат, пройденных за заход.</summary>
    public int EndlessBest(Session session) => session.Profile.EndlessBest;
}
