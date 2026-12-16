# LAN Share

[ภาษาไทย](README.md) · **English**

Share a folder from Windows so other devices on the same local network can download its files in a browser. Send a link or let the recipient scan a QR code.

![LAN Share in English with the folder, network, port, and Start controls](docs/images/desktop-en.png)

## Open the app

Run `LanShare.exe` on Windows x64. The executable includes the .NET runtime. [Download LanShare.exe](https://github.com/Pathomkung/LanShare/releases/latest/download/LanShare.exe)

## Share a folder

1. Select **Browse folders**, paste a full path such as `D:\Share`, or drag a folder into the app.
2. Select the IPv4 address for the Wi-Fi or Ethernet network the recipient uses. Use port `8080` or enter an available port.
3. Select **Start**, then select **Copy link** or let the recipient scan the QR code on your screen.
4. Select **Stop** or close the app to end sharing. Send a new link when you start another share.

Select the globe icon in the top-right corner to switch between **TH** and **EN**. The app remembers your language and uses it as the default for the download page.

![LAN Share while sharing, with the download link, Copy link button, and QR code](docs/images/desktop-sharing-en.png)

The screenshot uses a sample link on `127.0.0.1`. Send the link or QR code that the app displays for your share.

## Download on another device

Open the link on a device on the same local network. Open a subfolder or select a file to download it. The globe icon lets each recipient change the page language. The browser remembers the recipient's choice when they reopen the same share link.

![English download page with sample folders, download buttons, and the TH and EN language switch](docs/images/download-en.png)

## Sharing scope

- Anyone on the same IPv4 subnet with the link can download files in the shared folder and its subfolders, including files added during the share.
- LAN Share uses unencrypted HTTP and serves downloads only. Use a trusted network and share a folder that contains the files you intend to send.
- The download page skips hidden files, system files, names that start with a dot, and reparse points such as symbolic links and junctions. If a cloud file is missing, copy it to a regular local folder and share that folder.
- If the recipient cannot open the link, check the selected network and use the current link. LAN Share uses your existing firewall settings. Check whether Windows Firewall allows `LanShare.exe` on the trusted network. [Microsoft Windows Firewall guidance](https://support.microsoft.com/en-us/windows/security/firewall/risks-of-allowing-apps-through-windows-firewall)

## Build from source

Use Windows and the .NET SDK 10 or later. Open PowerShell in the project root.

```powershell
dotnet restore .\LanShare\LanShare.csproj --locked-mode
dotnet publish .\LanShare\LanShare.csproj -c Release --no-restore -o .\publish
```

The executable is `publish\LanShare.exe`. The app uses WPF, ASP.NET Core Kestrel, and QRCoder. [Third-party notices](LanShare/Notices.txt)

## Test with sample files

Use the .NET SDK, the .NET 10 Desktop Runtime, the ASP.NET Core 10 Runtime, and Python 3. The tests serve files on `127.0.0.1`. Run `seed` with an empty test folder.

```powershell
Set-Location .\qa
python -X utf8 .\check_share.py seed .\shared
dotnet run --project .\UiCheck -- shared
dotnet build .\ServerCheck
python -X utf8 .\run.py
```

With Playwright for Python and Google Chrome installed, run `python -X utf8 .\web_check.py` from `qa` to test the download page.
