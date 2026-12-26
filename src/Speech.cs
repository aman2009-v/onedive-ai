using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
sealed class Speech
{
    static readonly Guid Events = new("7b8fcb42-0e9d-4f00-a048-7b04d6179d3d");
    static dynamic Make(string name) => Activator.CreateInstance(Type.GetTypeFromProgID("SAPI." + name, true)!)!;
    dynamic? engine, context, grammar, voice;
    Delegate? final, partial;
    public static List<string> Inputs()
    {
        var names = new List<string>();
        dynamic r = Make("SpInprocRecognizer");
        try
        {
            dynamic devices = r.GetAudioInputs();
            for (int i = 0; i < devices.Count; i++) names.Add((string)devices.Item(i).GetDescription());
        }
        finally { Marshal.FinalReleaseComObject(r); }
        return names;
    }
    public void Listen(int index, Action<string, bool> onText, bool calibration = false)
    {
        Stop();
        engine = Make("SpInprocRecognizer");
        engine.AudioInput = engine.GetAudioInputs().Item(Math.Max(0, index));
        context = engine.CreateRecoContext();
        void Text(object result, bool done)
        {
            try { onText((string)((dynamic)result).PhraseInfo.GetText(), done); } catch { }
        }
        final = new Action<int, object, int, object>((_, _, _, r) => Text(r, true));
        partial = new Action<int, object, object>((_, _, r) => Text(r, false));
        ComEventsHelper.Combine((object)context, Events, 7, final);
        ComEventsHelper.Combine((object)context, Events, 8, partial);
        grammar = context.CreateGrammar(1);
        if (calibration)
        {
            dynamic rules = grammar.Rules;
            dynamic rule = rules.Add("Test", 1 | 32, 1);
            dynamic start = rule.InitialState;
            foreach (var phrase in new[] { "hello world", "good morning", "stop listening", "open calculator", "thank you" }) start.AddWordTransition(null, phrase);
            rules.Commit();
            grammar.CmdSetRuleState("Test", 1);
            return;
        }
        grammar.DictationLoad();
        grammar.DictationSetState(1);
    }
    public void Say(string text)
    {
        voice ??= Make("SpVoice");
        voice.Speak(text, 1 | 2 | 16);
    }
    public void Stop()
    {
        try { voice?.Speak("", 3); } catch { }
        try { grammar?.DictationSetState(0); } catch { }
        try { if (engine != null) engine.State = 0; } catch { }
        try { if (context != null && final != null) ComEventsHelper.Remove((object)context!, Events, 7, final!); } catch { }
        try { if (context != null && partial != null) ComEventsHelper.Remove((object)context!, Events, 8, partial!); } catch { }
        foreach (object? obj in new object?[] { grammar, context, engine, voice }) if (obj != null) try { Marshal.FinalReleaseComObject(obj); } catch { }
        grammar = context = engine = voice = null;
    }
}
