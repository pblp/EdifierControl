using System;
using System.Threading;
using EdifierControl;

internal static class VerifyLive
{
    [STAThread]
    static int Main()
    {
        var session = new HeadphoneSession();
        session.Log += t => Console.WriteLine("LOG " + t);
        session.StateChanged += () =>
        {
            var st = session.State;
            Console.WriteLine("STATE bat=" + st.Battery + " fw=" + st.Firmware + " anc=" + st.Anc.ToString("X2") +
                              " mode=" + st.AudioMode.ToString("X2") + " eq=" + st.Eq.ToString("X2") +
                              " name=" + st.Name + " mac=" + st.Mac);
        };
        string mac = Environment.GetEnvironmentVariable("EDIFIER_MAC") ?? "";
        if (mac.Length == 0)
        {
            Console.WriteLine("Set EDIFIER_MAC to the headphone Bluetooth address.");
            return 1;
        }
        session.Connect(mac);
        Thread.Sleep(1500);
        Console.WriteLine("connected=" + session.IsConnected);
        session.SetAudioMode(EdifierProtocol.ModeGame);
        Thread.Sleep(400);
        session.Refresh();
        Thread.Sleep(1200);
        var audio = AudioProfile.ApplyListenOnly(mac, true);
        Console.WriteLine("AUDIO ok=" + audio.Ok);
        Console.WriteLine(audio.Summary);
        Console.WriteLine(AudioProfile.StatusLine());
        Console.WriteLine("DISCORD subsystem=" + DiscordSetup.ReadSubsystem());
        Console.WriteLine(BluetoothHealth.Describe());
        session.SetAudioMode(EdifierProtocol.ModeMusic);
        Thread.Sleep(400);
        session.Disconnect();
        return session.State.Battery >= 0 ? 0 : 2;
    }
}
