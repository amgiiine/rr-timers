// Test-only stub of System.Speech.Synthesis for the Linux-side selftest compile.
// Ubuntu's Mono packaging no longer ships System.Speech.dll; this stub matches the
// exact member surface RRTimers.cs uses (ctor, SetOutputToDefaultAudioDevice, Volume,
// Speak). The Windows build (build.ps1) references the real System.Speech from the GAC
// and never sees this file. It says nothing and stores nothing.
using System;

namespace System.Speech.Synthesis
{
    public class SpeechSynthesizer
    {
        public SpeechSynthesizer() { }
        public void SetOutputToDefaultAudioDevice() { }
        public int Volume { set { } }
        public void Speak(string textToSpeak) { }
    }
}
