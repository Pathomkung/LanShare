namespace LanShare;

internal sealed class WindowText(DisplayLanguage language)
{
    internal DisplayLanguage Language { get; } = language;

    public string LanguageCode => Language.ShortCode;
    public string LanguageName => Text("ภาษาไทย", "English language");
    public string LanguageSwitchHint => Language.SwitchHint;
    public string Tagline => Text("แชร์ไฟล์ในเครือข่ายเดียวกัน", "Share files on your local network");
    public string Folder => Text("โฟลเดอร์ที่จะแชร์", "Folder to share");
    public string FolderHint => Text("วางพาธ หรือลากโฟลเดอร์มาที่นี่", "Paste a path or drag a folder here");
    public string Browse => Text("เลือกโฟลเดอร์", "Browse folders");
    public string Network => Text("เครือข่าย (IPv4)", "Network (IPv4)");
    public string NoNetwork => Text("ไม่พบเครือข่าย LAN", "No LAN network found");
    public string Port => Text("พอร์ต", "Port");
    public string DownloadFromDevice => Text("ดาวน์โหลดจากอีกเครื่อง", "Download on another device");
    public string DownloadHint => Text(
        "กดเริ่มแชร์เพื่อรับลิงก์และ QR Code สำหรับอุปกรณ์ในเครือข่ายเดียวกัน",
        "Start sharing to get a link and QR code you can open on a phone or computer on the same network.");
    public string ScanQr => Text("สแกนคิวอาร์โค้ดเพื่อเปิดหน้าดาวน์โหลด", "Scan the QR code to open the download page");
    public string DownloadLink => Text("ลิงก์ดาวน์โหลด", "Download link");
    public string CopyLink => Text("คัดลอกลิงก์", "Copy link");
    public string OpenBrowser => Text("เปิดในเบราว์เซอร์", "Open in browser");

    internal string Idle => Text("ยังไม่แชร์", "Not sharing");
    internal string Sharing => Text("กำลังแชร์", "Sharing");
    internal string Transferring(int count) => Text($"กำลังส่ง {count} ไฟล์",
        count == 1 ? "Sending 1 file" : $"Sending {count} files");
    internal string Start => Text("เริ่มแชร์", "Start");
    internal string Stop => Text("หยุดแชร์", "Stop");
    internal string Starting => Text("กำลังเริ่มแชร์…", "Starting…");
    internal string Stopping => Text("กำลังหยุดแชร์…", "Stopping…");
    internal string Copied => Text("คัดลอกแล้ว", "Copied");
    internal string IdleFootnote => Text(
        "ดาวน์โหลดได้อย่างเดียว  ·  กดหยุดแชร์หรือปิดหน้าต่างเพื่อหยุดแชร์",
        "Download only  ·  Select Stop or close this window to stop sharing");
    internal string SharingFootnote => Text(
        "ทุกคนใน LAN ที่มีลิงก์ดาวน์โหลดได้  ·  HTTP ไม่เข้ารหัส",
        "Anyone on this LAN with the link can download  ·  HTTP is unencrypted");

    internal string NetworkChanged => Text(
        "หยุดแชร์แล้วเนื่องจากเครือข่ายเปลี่ยน กรุณาเลือกเครือข่ายแล้วกดเริ่มแชร์อีกครั้ง",
        "Sharing stopped because the network changed. Select a network and click Start again.");
    internal string DropOneFolder => Text(
        "กรุณาลากโฟลเดอร์มาวางครั้งละหนึ่งโฟลเดอร์", "Drag one folder at a time.");
    internal string FolderRequired => Text(
        "เลือกโฟลเดอร์หรือระบุพาธเต็มก่อนกดเริ่มแชร์", "Choose a folder or enter its full path before starting.");
    internal string InvalidPort => Text(
        "กรอกพอร์ตเป็นตัวเลขตั้งแต่ 1 ถึง 65535", "Enter a port number from 1 to 65535.");
    internal string NetworkRequired => Text(
        "เชื่อมต่อ Wi-Fi หรือสาย LAN แล้วเลือกเครือข่ายอีกครั้ง", "Connect to Wi-Fi or Ethernet, then select a network.");
    internal string AddressUnavailable => Text(
        "ไม่พบ IP ที่เลือก กรุณาตรวจสอบเครือข่ายอีกครั้ง", "The selected IP address is unavailable. Check your network.");
    internal string PortUnavailable(int port) => Text(
        $"เปิดพอร์ต {port} ไม่ได้ อาจมีโปรแกรมอื่นใช้งานอยู่ ลองเปลี่ยนพอร์ตแล้วกดเริ่มแชร์อีกครั้ง",
        $"Could not open port {port}. Another app may be using it. Choose a different port and click Start again.");
    internal string FolderUnavailable => Text(
        "เปิดโฟลเดอร์นี้ไม่ได้ ตรวจสอบพาธและสิทธิ์ในการอ่าน หรือเลือกโฟลเดอร์อื่น",
        "Could not open this folder. Check the path and read permissions or choose another folder.");
    internal string StartFailed => Text(
        "เริ่มแชร์ไม่ได้ กรุณาตรวจสอบเครือข่ายและพอร์ต แล้วลองอีกครั้ง",
        "Could not start sharing. Check your network and port, then try again.");
    internal string CopyFailed => Text("กด Ctrl+C เพื่อคัดลอกลิงก์", "Press Ctrl+C to copy the link.");
    internal string BrowserFailed => Text(
        "เปิดเบราว์เซอร์ไม่ได้ ลองคัดลอกลิงก์ไปเปิดเอง", "Could not open a browser. Copy the link and open it manually.");

    private string Text(string thai, string english) => Language.Text(thai, english);
}
