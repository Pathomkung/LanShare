# LAN Share

**ภาษาไทย** · [English](README.en.md)

แชร์โฟลเดอร์จาก Windows ให้อุปกรณ์ในเครือข่ายเดียวกันดาวน์โหลดผ่านเว็บเบราว์เซอร์ ส่งลิงก์หรือให้ผู้รับสแกน QR Code ผู้รับใช้เบราว์เซอร์ที่มีอยู่ได้เลย

![หน้าต่าง LAN Share ภาษาไทย แสดงช่องเลือกโฟลเดอร์ เครือข่าย พอร์ต และปุ่มเริ่มแชร์](docs/images/desktop-th.png)

## เปิดแอป

เปิด `LanShare.exe` บน Windows x64 ตัวไฟล์รวม .NET Runtime ไว้แล้ว [ดาวน์โหลด LanShare.exe](https://github.com/Pathomkung/LanShare/releases/latest/download/LanShare.exe)

## แชร์โฟลเดอร์

1. กด **เลือกโฟลเดอร์** วางพาธเต็ม เช่น `D:\Share` หรือลากโฟลเดอร์มาวางในแอป
2. เลือกเครือข่าย IPv4 ของ Wi-Fi หรือสาย LAN ที่ผู้รับใช้อยู่ ใช้พอร์ต `8080` หรือระบุพอร์ตที่ว่าง
3. กด **เริ่มแชร์** แล้วกด **คัดลอกลิงก์** หรือให้ผู้รับสแกน QR Code บนหน้าจอ
4. กด **หยุดแชร์** หรือปิดแอปเมื่อต้องการหยุดแชร์ เมื่อเริ่มแชร์ใหม่ ให้ส่งลิงก์ใหม่ให้ผู้รับ

กดปุ่มรูปโลกที่มุมขวาบนเพื่อสลับ **TH** กับ **EN** แอปจะจำภาษาของคุณและใช้เป็นภาษาเริ่มต้นของหน้าดาวน์โหลด

![LAN Share ขณะกำลังแชร์ แสดงลิงก์ดาวน์โหลด ปุ่มคัดลอกลิงก์ และ QR Code](docs/images/desktop-sharing-th.png)

ภาพนี้ใช้ลิงก์ตัวอย่างที่ `127.0.0.1` เมื่อแชร์ไฟล์ ให้ส่งลิงก์หรือ QR Code ที่แอปแสดงบนเครื่องของคุณ

## ดาวน์โหลดจากอีกเครื่อง

เปิดลิงก์บนอุปกรณ์ที่อยู่ในเครือข่ายเดียวกัน เปิดโฟลเดอร์ย่อยหรือเลือกไฟล์เพื่อดาวน์โหลด กดปุ่มรูปโลกบนหน้าเว็บเพื่อสลับภาษา เบราว์เซอร์จะจำภาษาของผู้รับเมื่อเปิดลิงก์เดิมอีกครั้ง

![หน้าดาวน์โหลดภาษาไทย แสดงโฟลเดอร์ตัวอย่าง ปุ่มดาวน์โหลด และปุ่มสลับ TH กับ EN](docs/images/download-th.png)

## ขอบเขตการแชร์

- ทุกคนในเครือข่ายย่อย IPv4 เดียวกันที่มีลิงก์สามารถดาวน์โหลดไฟล์ในโฟลเดอร์ที่แชร์และโฟลเดอร์ย่อย รวมถึงไฟล์ที่เพิ่มระหว่างแชร์
- LAN Share ใช้ HTTP แบบไม่เข้ารหัสและให้ดาวน์โหลดอย่างเดียว ใช้บนเครือข่ายที่เชื่อถือได้และเลือกเฉพาะโฟลเดอร์ที่ต้องการแชร์
- หน้าดาวน์โหลดข้ามไฟล์ซ่อน ไฟล์ระบบ ชื่อที่ขึ้นต้นด้วยจุด และรายการที่เป็น reparse point เช่น symbolic link และ junction หากไฟล์คลาวด์บางรายการไม่แสดง ให้คัดลอกไฟล์ไปยังโฟลเดอร์ปกติในเครื่องแล้วแชร์โฟลเดอร์นั้น
- หากผู้รับเปิดลิงก์ไม่ได้ ให้ตรวจเครือข่ายที่เลือกและใช้ลิงก์ล่าสุด LAN Share ใช้การตั้งค่าไฟร์วอลล์ที่มีอยู่ ตรวจสิทธิ์ของ `LanShare.exe` ใน Windows Firewall สำหรับเครือข่ายที่เชื่อถือได้ [คู่มือ Windows Firewall จาก Microsoft](https://support.microsoft.com/th-th/windows/security/firewall/risks-of-allowing-apps-through-windows-firewall)

## สร้างจากซอร์ส

ใช้ Windows และ .NET SDK 10 ขึ้นไป เปิด PowerShell ที่โฟลเดอร์หลักของโปรเจกต์

```powershell
dotnet restore .\LanShare\LanShare.csproj --locked-mode
dotnet publish .\LanShare\LanShare.csproj -c Release --no-restore -o .\publish
```

ผลลัพธ์อยู่ที่ `publish\LanShare.exe` โปรเจกต์ใช้ WPF, ASP.NET Core Kestrel และ QRCoder [ประกาศสิทธิ์ของซอฟต์แวร์ภายนอก](LanShare/Notices.txt)

## ทดสอบด้วยข้อมูลตัวอย่าง

ใช้ .NET SDK, .NET 10 Desktop Runtime, ASP.NET Core 10 Runtime และ Python 3 ชุดทดสอบเปิดเซิร์ฟเวอร์ที่ `127.0.0.1` ใช้คำสั่ง `seed` เมื่อโฟลเดอร์ทดสอบยังว่าง

```powershell
Set-Location .\qa
python -X utf8 .\check_share.py seed .\shared
dotnet run --project .\UiCheck -- shared
dotnet build .\ServerCheck
python -X utf8 .\run.py
```

หากมี Python Playwright และ Google Chrome ให้รัน `python -X utf8 .\web_check.py` ในโฟลเดอร์ `qa` เพื่อทดสอบหน้าดาวน์โหลด
