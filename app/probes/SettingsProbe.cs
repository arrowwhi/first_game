using Game.Menu;
using Godot;

namespace Game.App;

/// <summary>
/// Проба сценариев настроек и паузы в checks/menu/: <see cref="GameSettings"/> — статический класс C#, из GDScript
/// его не видно (статический класс — как пространство имён со свободными функциями в C++, экземпляра у него нет).
/// Путь файла настроек сценарий подменяет через <see cref="SetPath"/> до первого экрана. Ни в одной сцене не стоит,
/// сценарий создаёт её сам.
/// </summary>
public partial class SettingsProbe : Node
{
    public void SetPath(string path) => GameSettings.FilePath = path;
    public string SettingsPath() => GameSettings.FilePath;
    public void LoadSettings() => GameSettings.Load();
    public bool IsLoaded() => GameSettings.IsLoaded;
    public float Volume(string bus) => GameSettings.GetVolume(bus);
    public bool Fullscreen() => GameSettings.Fullscreen;
    public Vector2I WindowSize() => GameSettings.WindowSize;
    public bool VSync() => GameSettings.VSync;
    public string LastLoadError() => GameSettings.LastLoadError ?? "";
    public string LastSaveError() => GameSettings.LastSaveError ?? "";
    public bool SaveSettings() => GameSettings.Save();
    public void SetFullscreen(bool value) => GameSettings.SetFullscreen(value);
    public void SetWindowSize(Vector2I size) => GameSettings.SetWindowSize(size);
    public void SetVSync(bool value) => GameSettings.SetVSync(value);
    public bool DamageNumbers() => GameSettings.DamageNumbers;
    public bool HitEffects() => GameSettings.HitEffects;
    public bool CameraShake() => GameSettings.CameraShake;
    public bool EnemyHealthBars() => GameSettings.EnemyHealthBars;
    public void SetEnemyHealthBars(bool value) => GameSettings.SetEnemyHealthBars(value);
    public bool ControlHints() => GameSettings.ControlHints;
    public void SetControlHints(bool value) => GameSettings.SetControlHints(value);
    public void ResetBindings() => GameSettings.ResetBindings();
}
