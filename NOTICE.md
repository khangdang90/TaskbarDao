# Nguồn và giấy phép bên thứ ba

Mã nguồn của Window Islands Taskbar (TaskbarDao) theo giấy phép MIT, xem [LICENSE](LICENSE). File này ghi những phần của người khác.

## Có trong file exe

### .NET, WPF và Windows Forms

- Tác giả: .NET Foundation and Contributors
- Nguồn: https://github.com/dotnet/dotnet
- Giấy phép: MIT
- Các thành phần bên trong .NET có giấy phép riêng, liệt kê trong file `THIRD-PARTY-NOTICES.TXT` của gói NuGet `Microsoft.NETCore.App.Runtime.win-x64`.

```
The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### Microsoft.Windows.SDK.NET

- Tác giả: Microsoft Corporation
- Giấy phép: https://aka.ms/WinSDKLicenseURL

## Tham khảo

### Liquid Glass UI

- Tác giả: Bilal Abdullah Gürşen
- Nguồn: https://github.com/bilalgursen/liquid-glass
- Giấy phép: MIT
- Phần liên quan: hiệu ứng mặt kính trong `TaskbarDao/Services/Glass.cs`. Ý tưởng bẻ cong hình nền ở mép kính tham khảo từ dự án này; phần code được viết riêng bằng C#, không chép file nào.

```
MIT License

Copyright (c) 2026 Bilal Abdullah Gürşen

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
