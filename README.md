# Audio Compressor — مشروع ضغط الملفات الصوتية

تطبيق سطح مكتب بلغة C# / WinForms لضغط الملفات الصوتية بثلاث خوارزميات:
Delta Modulation (DM)، Adaptive Delta Modulation (ADM)، و DPCM.

## البناء والتشغيل
يتطلب .NET 8 SDK على ويندوز.

```
dotnet restore
dotnet run --project src/AudioCompressor.UI
```
أو افتح AudioCompressor.sln في Visual Studio واضغط F5.

## الهيكلية
- src/AudioCompressor.Core  : المنطق النقي (نماذج، عقود، خوارزميات). لا يعتمد على شيء.
- src/AudioCompressor.IO    : قراءة/كتابة WAV عبر NAudio. يعتمد على Core.
- src/AudioCompressor.UI    : واجهة WinForms. تعتمد على Core و IO.

قاعدة الاعتماد: UI → Core ← IO
