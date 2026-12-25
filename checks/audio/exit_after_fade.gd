extends SceneTree

# Сторож выхода из игры сразу после конца затухания музыки (CLAUDE.md, «Проверено на шаге 12»: утечка при выходе
# с музыкой). Сценарий включает трек меню, затем останавливает его (Sound.StopMusic: трек плавно затихает,
# в конце затухания Sound._Process зовёт Stop у плеера) и выходит в первом же кадре, где плеер музыки уже не играет.
# У остановленного плеера HasStreamPlayback() уже false, а его звук ещё в списке аудиосервера до ближайшего шага
# смешивания; если Sound._ExitTree не подождёт этот шаг (учёт недавней остановки, окно ExitRecentStopMsec), при
# закрытии игры в журнале «ObjectDB instances leaked at exit» и «N resources still in use at exit»
# (AudioStreamWAV, AudioStreamPlaybackWAV).
# Саму утечку сценарий увидеть не может: она печатается после quit(). Её ловит раннер checks/run.sh, как в любом
# запуске: строки WARNING/ERROR и «ObjectDB instances» без допуска (файла exit_after_fade.allow нет) — провал.
# Утечка в принципе вероятностная (шаг смешивания драйвера Dummy — раз в ~0,1 с, выход может успеть до него или
# после), но при выходе в кадре конца затухания мутация «ожидание без учёта недавней остановки» ловится в 16 запусках
# из 16, поэтому в манифесте одна строка audio/exit_after_fade.
# Запуск: HOME="$(mktemp -d)" godot-mono --headless --path . --fixed-fps 60 -s "$PWD/checks/audio/exit_after_fade.gd"

var checks := 0
var failures := 0

func ok(cond: bool, msg: String) -> void:
	checks += 1
	if cond:
		print("PASS ", msg)
	else:
		failures += 1
		print("FAIL ", msg)

func _initialize() -> void:
	run.call_deferred()

func music_players(snd: Node) -> Array:
	return snd.get_children().filter(func(p): return p is AudioStreamPlayer and p.bus == &"Music")

func run() -> void:
	var snd: Node = root.get_node("Sound")
	# Без сцены: экраны меню щёлкают звуками интерфейса (наведение на кнопку с фокусом), а плеер, который хоть раз
	# звучал, держит воспроизведение (HasStreamPlayback) и после конца звука, и Sound._ExitTree ждал бы шага
	# смешивания из-за него, не проверяя учёт недавней остановки музыки.
	var all := snd.get_children().filter(func(p): return p is AudioStreamPlayer or p is AudioStreamPlayer3D)
	var players := music_players(snd)
	snd.PlayMusic(&"music_menu")
	for i in 30:
		await process_frame
	ok(String(snd.CurrentMusic) == "music_menu" and players.any(func(p): return p.playing),
		"трек меню играет (%s)" % snd.CurrentMusic)
	var others := all.filter(func(p): return not players.has(p) and p.has_stream_playback())
	ok(others.is_empty(), "кроме музыки, ни один плеер не звучал (%d)" % others.size())

	snd.StopMusic()
	var waited := 0
	while players.any(func(p): return p.playing) and waited < 600:
		await process_frame
		waited += 1
	ok(waited < 600, "затухание кончилось остановкой плеера через %d кадров" % waited)
	var any_playback: bool = all.any(func(p): return p.has_stream_playback())
	ok(not any_playback, "после затухания ни у одного плеера нет воспроизведения: выход опирается на учёт недавней остановки")

	print("ИТОГ: проверок %d, провалов %d" % [checks, failures])
	# Выход в том же кадре: между остановкой плеера и закрытием аудиосервера — только _ExitTree автозагрузок.
	quit(1 if failures > 0 else 0)
