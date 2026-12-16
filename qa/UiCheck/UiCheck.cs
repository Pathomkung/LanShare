using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace LanShare;
public class UiCheck
{
    static void Assert(bool good, string reason) { if(!good) throw new Exception(reason); }
    static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    static async Task Ready(MainWindow w)
    {
        for (int i=0; i<100 && !w.Toggle.IsEnabled; i++) await Task.Delay(50);
        Assert(w.Toggle.IsEnabled, "Action timeout");
        await Task.Delay(120);
    }
    static void Save(MainWindow w, string name)
    {
        var view=(FrameworkElement)w.Content;
        view.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth), (int)Math.Ceiling(view.ActualHeight),96,96,PixelFormats.Pbgra32);
        var canvas=new DrawingVisual();
        using(var c=canvas.RenderOpen())
        {
            var r=new Rect(0,0,view.ActualWidth,view.ActualHeight);
            c.DrawRectangle(w.Background,null,r);
            c.DrawRectangle(new VisualBrush(view){ViewboxUnits=BrushMappingMode.Absolute, Viewbox=r, Stretch=Stretch.Fill},null,r);
        }
        bmp.Render(canvas);
        PngBitmapEncoder encoder=new();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var fs=File.Create(name+".png");
        encoder.Save(fs);
    }
    [STAThread]
    public static int Main(string[] args)
    {
        var app=new App();
        app.InitializeComponent();
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var preferencesKey = $@"Software\LanShare.QA.{Guid.NewGuid():N}";
        var w = new MainWindow(preferencesKey) { ShowInTaskbar = false, Left = -8000, Top = -4000 };
        app.MainWindow = w;
        int result=1;
        w.Loaded += async (_, _) =>
        {
            try
            {
                await Task.Delay(300);
                Save(w,"idle");
                Console.WriteLine($"Default network: {w.Networks.SelectedItem}");
                var languageFace = (Border)w.LanguageButton.Template.FindName("Face", w.LanguageButton);
                var idleLanguageBackground = ((SolidColorBrush)languageFace.Background).Color;
                var idleLanguageBorder = ((SolidColorBrush)languageFace.BorderBrush).Color;
                Assert(w.Language.IetfLanguageTag.Equals("th-TH", StringComparison.OrdinalIgnoreCase)
                    && w.ToggleCaption.Text == "เริ่มแชร์" && w.FolderLabel.Text == "โฟลเดอร์ที่จะแชร์",
                    "New installation did not default to Thai");
                Click(w.Toggle);
                await Ready(w);
                Assert(w.Warning.IsVisible && w.Warning.Text.Contains("ระบุพาธเต็ม"), "Missing Thai validation warning");
                Click(w.LanguageButton);
                Assert(w.Language.IetfLanguageTag.Equals("en-US", StringComparison.OrdinalIgnoreCase)
                    && w.FolderLabel.Text == "Folder to share"
                    && AutomationProperties.GetName(w.Toggle) == "Start", "Desktop did not switch to English");
                Assert(!w.LanguageButton.IsPressed && ((SolidColorBrush)languageFace.Background).Color == idleLanguageBackground
                    && ((SolidColorBrush)languageFace.BorderBrush).Color == idleLanguageBorder,
                    "Language button did not return to its normal appearance");
                Assert(AutomationProperties.GetName(w.LanguageButton) == "English language"
                    && AutomationProperties.GetHelpText(w.LanguageButton) == "Switch to Thai (ไทย)",
                    "Language button did not announce its current language and action");
                Assert(w.Warning.IsVisible && w.Warning.Text.Contains("enter its full path"), "Visible warning did not switch");
                w.FolderPath.Text=Path.GetFullPath(args[0]);
                w.Port.Text="70000";
                Click(w.Toggle);
                await Ready(w);
                Assert(w.Warning.IsVisible, "Bad port");
                Save(w,"bad-port");
                w.Networks.ItemsSource=new[]{new LanAddress("ทดสอบ",IPAddress.Loopback,8,0)};
                w.Networks.SelectedIndex=0;
                using var probe=new TcpListener(IPAddress.Loopback,0);
                probe.Start();
                int port=((IPEndPoint)probe.LocalEndpoint).Port;
                w.Port.Text=port.ToString();
                Click(w.Toggle);
                await Ready(w);
                Assert(w.Warning.Text.Contains(port.ToString()), "Port collision error: "+w.Warning.Text);
                probe.Stop();
                Click(w.Toggle);
                await Ready(w);
                Assert(w.ToggleCaption.Text=="Stop", "Not started "+w.Warning.Text);
                Assert(w.QrImage.Source!=null && !w.Settings.IsEnabled,"No QR or settings not locked");
                Console.WriteLine("URL "+ w.Url.Text);
                File.WriteAllText("ui-url.txt", w.Url.Text);
                Save(w,"running");
                using var client=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(5)};
                var activeLink = w.Url.Text;
                var html = await client.GetStringAsync(activeLink);
                Assert(html.Contains("<html lang=\"en\">") && html.Contains("Last modified"), "No English listing");
                Click(w.LanguageButton);
                Assert(w.Url.Text == activeLink && w.ToggleCaption.Text == "หยุดแชร์" && w.Status.Text == "กำลังแชร์",
                    "Switching to Thai changed the running share");
                using var response = await client.GetAsync(activeLink);
                html = await response.Content.ReadAsStringAsync();
                Assert(response.Content.Headers.ContentLanguage.Contains("th")
                    && html.Contains("<html lang=\"th\">") && html.Contains("แก้ไขล่าสุด"), "No Thai listing");
                Click(w.LanguageButton);
                Click(w.Toggle);
                await Ready(w);
                Assert(w.Url.Text.Length==0 && w.QrImage.Source==null && w.ToggleCaption.Text=="Start", "Incomplete stop");
                w.Networks.ItemsSource=new[]{new LanAddress("ทดสอบ",IPAddress.Loopback,8,0)};
                w.Networks.SelectedIndex=0;
                Click(w.Toggle);
                await Ready(w);
                Assert(w.ToggleCaption.Text=="Stop", "Unable to start again");
                var link=w.Url.Text;
                bool closed=false;
                w.Closed+=(_,_)=>closed=true;
                w.Close();
                for(int i=0;i<100&&!closed;i++) await Task.Delay(50);
                Assert(closed,"Window did not close");
                try { await client.GetStringAsync(link); throw new Exception("Listening after exit"); }
                catch (HttpRequestException) { }
                var reopened = new MainWindow(preferencesKey);
                try
                {
                    Assert(reopened.Language.IetfLanguageTag.Equals("en-US", StringComparison.OrdinalIgnoreCase)
                        && reopened.ToggleCaption.Text == "Start",
                        "English preference was not saved");
                }
                finally { reopened.Close(); }
                Console.WriteLine("PASS language button returns to normal, Thai and English UI, live download page switching, and saved language");
                Console.WriteLine("PASS UI empty input, invalid port, occupied port, Start, URL, read-only settings, QR, Stop and close while active");
                result=0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally
            {
                Registry.CurrentUser.DeleteSubKey(preferencesKey, throwOnMissingSubKey: false);
                app.Shutdown();
            }
        };
        app.Run();
        return result;
    }
}
