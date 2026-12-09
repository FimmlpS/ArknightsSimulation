using System;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Saves;

namespace ArknightsSimulation.Scripts.Simulation;

/// <summary>Plays Arknights tracks through a Godot audio player, following the game's BGM volume.</summary>
public static class SimulationBgm
{
    private static AudioStreamPlayer? _player;
    private static string? _currentFile;

    public static void Play(string file)
    {
        if (NGame.Instance == null)
        {
            return;
        }

        // Room setup and Resume can both call Play for the same hub file. Restarting the
        // stream cuts the first 1-2 seconds, so keep an already-playing track untouched.
        if (_currentFile == file && _player != null && GodotObject.IsInstanceValid(_player)
            && _player.Playing)
        {
            MegaCrit.Sts2.Core.Nodes.Audio.NRunMusicController.Instance?.StopMusic();
            return;
        }

        MegaCrit.Sts2.Core.Nodes.Audio.NRunMusicController.Instance?.StopMusic();
        if (_player == null || !GodotObject.IsInstanceValid(_player))
        {
            _player = new AudioStreamPlayer { Bus = "Master" };
            NGame.Instance.AddChild(_player);
        }

        var stream = ResourceLoader.Load<AudioStream>(
            $"res://ArknightsSimulation/audio/{file}");
        if (stream == null)
        {
            return;
        }

        if (stream is AudioStreamOggVorbis ogg)
        {
            ogg.Loop = true;
        }
        else if (stream is AudioStreamMP3 mp3)
        {
            mp3.Loop = true;
        }

        var settings = SaveManager.Instance.SettingsSave;
        var linear = Math.Max(0.0001f, settings.VolumeBgm * settings.VolumeMaster);
        _player.VolumeDb = Mathf.LinearToDb(linear * linear);
        _player.Stream = stream;
        _player.Play();
        _currentFile = file;
    }

    public static void Stop()
    {
        if (_player != null && GodotObject.IsInstanceValid(_player))
        {
            _player.Stop();
        }
        _currentFile = null;
    }
}
