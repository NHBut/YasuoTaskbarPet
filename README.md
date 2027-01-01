# Yasuo Chibi "Trăn Trối" Taskbar Pet (C# / WPF)

Tool desktop pet nhẹ, native cho Windows (`.NET 8 WPF`):
- **Yasuo Chibi đang trăn trối** ngồi ngay trên mép thanh Taskbar (nền trong suốt, always-on-top).
- **Hiệu ứng 60 FPS**: Thở dốc, run rẩy kiệt sức, chớp mắt chậm, tóc & khăn bay theo gió, lá phong bay, dải gió, và hào quang thoi thóp.
- **System Tray Icon**: Menu chuột phải tiếng Việt (Tạm dừng, Xuyên chuột, Kích thước, Độ mạnh gió & lá, Thoại trăn trối khi click, Khởi động cùng Windows, Đặt lại vị trí).

## Tải về & Chạy nhanh trên Windows
1. Tải file `YasuoTaskbarPet-win-x64.zip` ở mục **Releases** bên phải.
2. Giải nén ra Desktop (hoặc thư mục bất kỳ) và chạy **`YasuoTaskbarPet.exe`**.
   *(Yêu cầu máy đã cài [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)).*

## Tự build từ source
```powershell
dotnet build YasuoTaskbarPet/YasuoTaskbarPet.csproj -c Release
dotnet test YasuoTaskbarPet.Tests/YasuoTaskbarPet.Tests.csproj -c Release
```
