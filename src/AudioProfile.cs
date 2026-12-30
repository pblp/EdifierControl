using System;
using System.Collections.Generic;
using System.Text;

namespace EdifierControl
{
    internal sealed class AudioApplyResult
    {
        public bool Ok;
        public string Summary;
        public string StereoName;
        public string RealtekName;
        public float MicVolume;
        public float MicPeak;
    }

    internal static class AudioProfile
    {
        public const string StereoHint = "W820NB Plus Stereo";
        public const string HandsFreeHint = "Hands-Free";
        public const string RealtekMicHint = "Realtek";

        public static AudioApplyResult ApplyListenOnly(string mac, bool disableHandsFree)
        {
            var result = new AudioApplyResult();
            var log = new StringBuilder();

            if (disableHandsFree && !string.IsNullOrEmpty(mac))
            {
                string hf = BluetoothControl.SetHandsFree(mac, false);
                if (string.IsNullOrEmpty(hf))
                    log.AppendLine(Loc.T("HandsFreeOff"));
                else
                    log.AppendLine(Loc.F("HandsFreeFail", hf));
            }

            AudioEndpoint stereo = WindowsAudio.FindByName(false, StereoHint);
            AudioEndpoint realtek = FindRealtekMic();
            HideHandsFree(log);

            if (stereo != null)
            {
                WindowsAudio.SetVisible(stereo.Id, true);
                WindowsAudio.SetDefault(stereo.Id);
                result.StereoName = stereo.Name;
                log.AppendLine(Loc.F("Output", stereo.Name));
            }
            else
            {
                log.AppendLine(Loc.T("StereoMissing"));
            }

            if (realtek != null)
            {
                WindowsAudio.SetVisible(realtek.Id, true);
                WindowsAudio.SetDefault(realtek.Id);
                result.RealtekName = realtek.Name;
                float volume = WindowsAudio.GetMicVolume(realtek.Id);
                if (volume >= 0 && volume < 0.80f)
                {
                    WindowsAudio.SetMicVolume(realtek.Id, 0.90f);
                    volume = WindowsAudio.GetMicVolume(realtek.Id);
                    log.AppendLine(Loc.F("MicBoosted", Percent(volume)));
                }
                else
                {
                    WindowsAudio.SetMicVolume(realtek.Id, volume < 0 ? 0.90f : volume);
                    log.AppendLine(Loc.F("MicKept", realtek.Name, Percent(volume)));
                }
                result.MicVolume = volume;
                result.MicPeak = WindowsAudio.GetMicPeak(realtek.Id);
            }
            else
            {
                log.AppendLine(Loc.T("MicJack"));
            }

            result.Ok = stereo != null && realtek != null;
            result.Summary = log.ToString().Trim();
            return result;
        }

        public static AudioEndpoint FindRealtekMic()
        {
            foreach (AudioEndpoint ep in WindowsAudio.ListEndpoints(true, true))
            {
                if (string.IsNullOrEmpty(ep.SearchText)) continue;
                if (ep.SearchText.IndexOf("Realtek", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    (ep.SearchText.IndexOf("Микрофон", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     ep.SearchText.IndexOf("Microphone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     ep.SearchText.IndexOf("麦克风", StringComparison.OrdinalIgnoreCase) >= 0))
                    return ep;
            }
            return WindowsAudio.FindByName(true, "Realtek");
        }

        static void HideHandsFree(StringBuilder log)
        {
            int hidden = 0;
            foreach (bool capture in new[] { false, true })
            {
                foreach (AudioEndpoint ep in WindowsAudio.ListEndpoints(capture, true))
                {
                    if (string.IsNullOrEmpty(ep.SearchText)) continue;
                    bool handsFree = ep.SearchText.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     ep.SearchText.IndexOf("Handsfree", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (handsFree)
                    {
                        try
                        {
                            WindowsAudio.SetVisible(ep.Id, false);
                            hidden++;
                        }
                        catch (Exception ex)
                        {
                            log.AppendLine(Loc.F("HideFailed", ep.Name, ex.Message));
                        }
                    }
                }
            }
            if (hidden > 0)
                log.AppendLine(Loc.F("HandsFreeHidden", hidden));
        }

        public static string StatusLine()
        {
            string output = WindowsAudio.GetDefaultName(false);
            string input = WindowsAudio.GetDefaultName(true);
            return Loc.F("AudioNow",
                string.IsNullOrEmpty(output) ? Loc.T("None") : output,
                string.IsNullOrEmpty(input) ? Loc.T("None") : input);
        }

        static string Percent(float value)
        {
            if (value < 0) return Loc.T("Unknown");
            return ((int)Math.Round(value * 100)) + "%";
        }
    }
}
