using System;
using System.Collections.Generic;
using System.Linq;
using System.Speech.Synthesis;

namespace VugarPrepar3d
{
    /// <summary>Builds ATIS-style phraseology and speaks it.</summary>
    public class VoiceService : IDisposable
    {
        readonly SpeechSynthesizer _tts = new SpeechSynthesizer();
        char _info = 'A';

        public IEnumerable<string> Voices =>
            _tts.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name);

        public void SetVoice(string name) { if (!string.IsNullOrEmpty(name)) _tts.SelectVoice(name); }
        public int Rate { get => _tts.Rate; set => _tts.Rate = Math.Max(-10, Math.Min(10, value)); }
        public int Volume { get => _tts.Volume; set => _tts.Volume = Math.Max(0, Math.Min(100, value)); }
        public bool IsSpeaking => _tts.State == SynthesizerState.Speaking;

        public void Speak(string text)
        {
            _tts.SpeakAsyncCancelAll();
            _tts.SpeakAsync(text);
        }

        public void Stop() => _tts.SpeakAsyncCancelAll();

        static string Digits(int n) => string.Join(" ", n.ToString().PadLeft(3, '0').ToCharArray());

        /// <summary>Returns the broadcast text; letter advances each time (Alpha, Bravo, ...).</summary>
        public string BuildReport(WeatherData w, bool inHg, bool advanceLetter = true)
        {
            string[] phon = { "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India", "Juliet" };
            if (advanceLetter) _info = _info == 'J' ? 'A' : (char)(_info + 1);
            string letter = phon[_info - 'A'];

            int dir = ((int)Math.Round(w.WindDirDeg) % 360 + 360) % 360; if (dir == 0) dir = 360;
            int spd = (int)Math.Round(w.WindSpeedKt);
            string wind = spd < 1 ? "Wind calm." : $"Wind {Digits(dir)} degrees at {spd} knots.";

            double km = w.VisibilityM / 1000.0;
            string vis = km >= 10 ? "Visibility ten kilometers or more."
                       : km >= 1 ? $"Visibility {km:0.#} kilometers."
                       : $"Visibility {Math.Round(w.VisibilityM / 50) * 50:0} meters.";

            string wx = w.IsSnow ? "Snow." : w.IsRain ? "Rain." : "No precipitation.";
            string cloud = w.InCloud > 0.5 ? "Currently in cloud." : "";
            string temp = $"Temperature {w.TempC:0} degrees Celsius.";
            string qnh = inHg ? $"Altimeter {w.QnhHpa * 0.02953:0.00} inches."
                              : $"QNH {string.Join(" ", Math.Round(w.QnhHpa).ToString("0").ToCharArray())} hectopascals.";

            return $"Weather information {letter}. {wind} {vis} {wx} {cloud} {temp} {qnh} Advise you have information {letter}.";
        }

        public void Dispose() => _tts.Dispose();
    }
}