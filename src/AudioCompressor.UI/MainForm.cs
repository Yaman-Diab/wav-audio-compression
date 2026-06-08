using AudioCompressor.Core.Abstractions;
using AudioCompressor.Core.Codecs;
using AudioCompressor.Core.Models;
using AudioCompressor.IO;
using NAudio.Wave;

namespace AudioCompressor.UI;

public sealed class MainForm : Form
{
    private readonly IAudioFileService _fileService = new WavAudioFileService();

    private AudioData? _originalAudio;
    private AudioFileInfo? _originalInfo;
    private CompressionResult? _lastResult;
    private string? _loadedFilePath;

    private CancellationTokenSource? _cts;
    private WaveOutEvent? _player;
    private AudioFileReader? _playerReader;

    private WaveformControl _waveform = null!;
    private ComboBox _algorithmCombo = null!;
    private NumericUpDown _stepSizeInput = null!;
    private NumericUpDown _bitsInput = null!;
    private Label _propertiesLabel = null!;
    private ProgressBar _progressBar = null!;
    private Label _statusLabel = null!;
    private Label _bitsLabel = null!;
    private Label _stepLabel = null!;
    private Button _compressButton = null!;
    private Button _cancelButton = null!;
    private Button _playButton = null!;
    private Button _saveButton = null!;
    private Button _saveCompressedButton = null!;
    private Button _resetButton = null!;
    private TextBox _reportBox = null!;

    private CompressionSettings? _lastSettings;

    public MainForm()
    {
        BuildUi();
        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
    }

    /// <summary>
    /// Styles a button with a light face, a coloured border, and TEXT that
    /// matches the border colour — so the label stays readable against the
    /// dark window background (as requested).
    /// </summary>
    private static void StyleButton(Button b, Color accent)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderColor = accent;
        b.FlatAppearance.BorderSize = 2;
        b.BackColor = Color.FromArgb(245, 246, 250);
        b.ForeColor = accent;            // text colour == border colour
        b.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        b.Cursor = Cursors.Hand;
    }

    /// <summary>
    /// Shows/hides and adjusts setting controls based on which algorithm
    /// is selected. Each algorithm has different mathematically valid ranges.
    /// </summary>
    private void UpdateSettingsForAlgorithm()
    {
        string algo = (string)(_algorithmCombo.SelectedItem ?? "Delta Modulation");
        bool isDpcm = algo == "DPCM";

        // Step size is used by DM and ADM; DPCM ignores it entirely.
        _stepLabel.Enabled = !isDpcm;
        _stepSizeInput.Enabled = !isDpcm;

        // Quantization bits are DPCM-only.
        _bitsLabel.Enabled = isDpcm;
        _bitsInput.Enabled = isDpcm;

        // ADM adapts internally (min×2 ... max/2), so give it a
        // narrower starting range: a too-large initial step causes
        // the adaptive doubling to immediately saturate.
        if (algo == "Adaptive Delta Modulation")
        {
            _stepSizeInput.Maximum = 2000;
            if (_stepSizeInput.Value > 2000) _stepSizeInput.Value = 500;
            _stepLabel.Text = "الخطوة الأولية (ADM):";
        }
        else if (algo == "Delta Modulation")
        {
            _stepSizeInput.Maximum = 4000;
            _stepLabel.Text = "حجم الخطوة (Step):";
        }
        else // DPCM
        {
            _stepSizeInput.Maximum = 4000;
            _stepLabel.Text = "حجم الخطوة (غير مستخدم):";
        }
    }

    private void BuildUi()
    {
        Text = "Audio Compressor — مشروع الوسائط المتعددة";
        Size = new Size(960, 720);
        BackColor = Color.FromArgb(32, 34, 40);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9F);

        _waveform = new WaveformControl { Location = new Point(16, 16), Size = new Size(720, 160) };
        Controls.Add(_waveform);

        var openButton = new Button { Text = "فتح ملف…", Location = new Point(752, 16), Size = new Size(176, 34) };
        StyleButton(openButton, Color.FromArgb(15, 52, 96));
        openButton.Click += (_, _) => OpenFileDialogAndLoad();
        Controls.Add(openButton);

        _playButton = new Button { Text = "▶ تشغيل", Location = new Point(752, 56), Size = new Size(176, 34), Enabled = false };
        StyleButton(_playButton, Color.FromArgb(29, 158, 117));
        _playButton.Click += (_, _) => TogglePlayback();
        Controls.Add(_playButton);

        _propertiesLabel = new Label
        {
            Location = new Point(16, 188), Size = new Size(720, 110),
            BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(8),
            Text = "لم يُحمَّل ملف بعد. اسحب ملف .wav إلى النافذة أو اضغط \"فتح ملف\"."
        };
        Controls.Add(_propertiesLabel);

        var settingsBox = new GroupBox { Text = "إعدادات الضغط", Location = new Point(752, 96), Size = new Size(176, 220), ForeColor = Color.White };
        _algorithmCombo = new ComboBox { Location = new Point(12, 28), Size = new Size(150, 24), DropDownStyle = ComboBoxStyle.DropDownList };
        _algorithmCombo.Items.AddRange(CodecFactory.AvailableAlgorithms.ToArray());
        _algorithmCombo.SelectedIndex = 0;
        _algorithmCombo.SelectedIndexChanged += (_, _) => UpdateSettingsForAlgorithm();
        settingsBox.Controls.Add(_algorithmCombo);

        _stepLabel = new Label { Text = "حجم الخطوة (Step):", Location = new Point(12, 62), Size = new Size(150, 18) };
        settingsBox.Controls.Add(_stepLabel);
        // Valid range: 100–4000. Below 100 → severe granular noise.
        // Above 4000 → permanent slope overload on 16-bit audio.
        _stepSizeInput = new NumericUpDown { Location = new Point(12, 82), Size = new Size(150, 24), Minimum = 100, Maximum = 4000, Value = 200, Increment = 50 };
        settingsBox.Controls.Add(_stepSizeInput);

        _bitsLabel = new Label { Text = "بتات التكميم (DPCM فقط):", Location = new Point(12, 114), Size = new Size(150, 32) };
        settingsBox.Controls.Add(_bitsLabel);
        // Meaningful DPCM range: 2 (8:1 ratio) to 8 (2:1, near-lossless).
        // 1 bit == DM/ADM; 8 bits == near-lossless but tiny gain.
        _bitsInput = new NumericUpDown { Location = new Point(12, 148), Size = new Size(150, 24), Minimum = 2, Maximum = 8, Value = 4 };
        settingsBox.Controls.Add(_bitsInput);
        Controls.Add(settingsBox);

        // Set correct initial state for the default algorithm (DM).
        UpdateSettingsForAlgorithm();

        _compressButton = new Button { Text = "ضغط", Location = new Point(16, 312), Size = new Size(110, 38), Enabled = false };
        StyleButton(_compressButton, Color.FromArgb(29, 158, 117));   // أخضر
        _compressButton.Click += async (_, _) => await CompressAsync();
        Controls.Add(_compressButton);

        _cancelButton = new Button { Text = "إلغاء", Location = new Point(134, 312), Size = new Size(100, 38), Enabled = false };
        StyleButton(_cancelButton, Color.FromArgb(192, 57, 43));      // أحمر
        _cancelButton.Click += (_, _) => _cts?.Cancel();
        Controls.Add(_cancelButton);

        _saveCompressedButton = new Button { Text = "حفظ المضغوط…", Location = new Point(242, 312), Size = new Size(150, 38), Enabled = false };
        StyleButton(_saveCompressedButton, Color.FromArgb(83, 52, 131)); // بنفسجي
        _saveCompressedButton.Click += (_, _) => SaveCompressed();
        Controls.Add(_saveCompressedButton);

        _saveButton = new Button { Text = "حفظ WAV المعاد…", Location = new Point(400, 312), Size = new Size(170, 38), Enabled = false };
        StyleButton(_saveButton, Color.FromArgb(15, 52, 96));        // أزرق
        _saveButton.Click += (_, _) => SaveDecompressed();
        Controls.Add(_saveButton);

        _resetButton = new Button { Text = "إعادة ضبط", Location = new Point(578, 312), Size = new Size(110, 38), Enabled = false };
        StyleButton(_resetButton, Color.FromArgb(120, 120, 130));    // رمادي
        _resetButton.Click += (_, _) => ResetToOriginal();
        Controls.Add(_resetButton);

        _progressBar = new ProgressBar { Location = new Point(16, 360), Size = new Size(720, 24) };
        Controls.Add(_progressBar);

        _statusLabel = new Label { Location = new Point(16, 390), Size = new Size(720, 20), Text = "جاهز." };
        Controls.Add(_statusLabel);

        _reportBox = new TextBox
        {
            Location = new Point(16, 416), Size = new Size(912, 250),
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(24, 26, 32), ForeColor = Color.FromArgb(0, 220, 170),
            Font = new Font("Consolas", 9.5F)
        };
        Controls.Add(_reportBox);
    }

    // ---- Drag & drop (requirement 1) ----
    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            e.Effect = DragDropEffects.Copy;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            LoadFile(files[0]);
    }

    private void OpenFileDialogAndLoad()
    {
        using var dialog = new OpenFileDialog { Filter = "ملفات صوتية|*.wav;*.mp3|كل الملفات|*.*" };
        if (dialog.ShowDialog() == DialogResult.OK)
            LoadFile(dialog.FileName);
    }

    private void LoadFile(string path)
    {
        try
        {
            StopPlayback();
            _loadedFilePath = path;
            _originalInfo = _fileService.ReadInfo(path);
            _originalAudio = _fileService.ReadSamples(path);

            _waveform.SetSamples(_originalAudio.Samples);
            ShowProperties(_originalInfo);

            _compressButton.Enabled = true;
            _playButton.Enabled = true;
            _resetButton.Enabled = true;
            _statusLabel.Text = "تم تحميل الملف.";
            _reportBox.Clear();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"تعذّر فتح الملف:\n{ex.Message}", "خطأ",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ---- Properties display (requirement 3) ----
    private void ShowProperties(AudioFileInfo info)
    {
        _propertiesLabel.Text =
            $"الاسم: {info.FileName}\n" +
            $"الحجم: {info.FileSizeReadable}     المدة: {info.Duration:mm\\:ss\\.ff}\n" +
            $"معدل العينات: {info.SampleRate} Hz     القنوات: {info.Channels}\n" +
            $"عمق البت: {info.BitsPerSample}-bit     معدل البت: {info.BitRate / 1000} kbps\n" +
            $"الترميز: {info.Encoding}";
    }

    // ---- Compression (requirements 4, 6, 7, 8, 10) ----
    private async Task CompressAsync()
    {
        if (_originalAudio is null || _originalInfo is null) return;

        var settings = new CompressionSettings
        {
            StepSize = (int)_stepSizeInput.Value,
            QuantizationBits = (int)_bitsInput.Value
        };
        IAudioCodec codec = CodecFactory.Create((string)_algorithmCombo.SelectedItem!);

        _cts = new CancellationTokenSource();
        SetBusy(true);
        _progressBar.Value = 0;

        var progress = new Progress<CompressionProgress>(p =>
        {
            _progressBar.Value = Math.Clamp(p.Percent, 0, 100);
            _statusLabel.Text = $"جارٍ الضغط… {p.Percent}%   النسبة الحالية ≈ {p.CurrentRatio:F1}:1";
        });

        try
        {
            AudioData audio = _originalAudio;
            CancellationToken token = _cts.Token;

            // Run the CPU-bound work off the UI thread so the window stays responsive.
            CompressionResult result = await Task.Run(
                () => codec.Compress(audio, settings, progress, token), token);

            // Verify round-trip by decompressing immediately.
            AudioData restored = await Task.Run(
                () => codec.Decompress(result.CompressedData, settings, token), token);

            _lastResult = result;
            _lastSettings = settings;
            _waveform.SetSamples(restored.Samples);
            ShowReport(result, _originalInfo);
            _saveButton.Enabled = true;
            _saveCompressedButton.Enabled = true;
            _progressBar.Value = 100;
            _statusLabel.Text = "اكتمل الضغط.";
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "أُلغيت العملية.";
            _progressBar.Value = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"خطأ أثناء الضغط:\n{ex.Message}", "خطأ",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
            _cts?.Dispose();
            _cts = null;
        }
    }

    // ---- Report (requirement 10) ----
    private void ShowReport(CompressionResult result, AudioFileInfo info)
    {
        _reportBox.Text = string.Join(Environment.NewLine, new[]
        {
            "════════ تقرير الضغط ════════",
            $"الخوارزمية:            {result.AlgorithmName}",
            $"الحجم قبل الضغط:       {result.OriginalSizeBytes:N0} بايت  ({info.BitsPerSample}-bit PCM)",
            $"حجم البيانات المضغوطة:  {result.CompressedSizeBytes:N0} بايت  (ملف .acmp)",
            $"نسبة الضغط:            {result.CompressionRatio:F2} : 1",
            $"التوفير في الحجم:      {result.SpaceSavingPercent:F1}%",
            $"الزمن المستغرق:        {result.Elapsed.TotalMilliseconds:F0} مللي ثانية",
            "",
            "════════ إعدادات الضغط ════════",
            $"معدل العينات:          {info.SampleRate} Hz",
            $"عدد القنوات:           {info.Channels}",
            $"حجم الخطوة (Step):     {_stepSizeInput.Value}",
            $"بتات التكميم (DPCM):   {_bitsInput.Value}",
            "",
            "════════ خيارات الحفظ ════════",
            $"[حفظ المضغوط]  → ملف .acmp  ≈ {result.CompressedSizeBytes:N0} بايت  ← الملف الصغير الفعلي",
            $"[حفظ WAV المعاد] → ملف .wav 8-bit ≈ {result.OriginalSizeBytes / 2:N0} بايت  ← قابل للتشغيل",
        });
    }

    // ---- Playback (requirement 2) ----
    private void TogglePlayback()
    {
        if (_player is { PlaybackState: PlaybackState.Playing })
        {
            StopPlayback();
            return;
        }
        if (_loadedFilePath is null) return;

        _playerReader = new AudioFileReader(_loadedFilePath);
        _player = new WaveOutEvent();
        _player.Init(_playerReader);
        _player.PlaybackStopped += (_, _) => BeginInvoke(StopPlayback);
        _player.Play();
        _playButton.Text = "■ إيقاف";
    }

    private void StopPlayback()
    {
        _player?.Stop();
        _player?.Dispose();
        _playerReader?.Dispose();
        _player = null;
        _playerReader = null;
        _playButton.Text = "▶ تشغيل";
    }

    // ---- Save the REAL compressed file (the small one) ----
    private void SaveCompressed()
    {
        if (_lastResult is null) return;

        using var dialog = new SaveFileDialog
        {
            Filter = "ملف مضغوط|*.acmp",
            FileName = "output.acmp"
        };
        if (dialog.ShowDialog() != DialogResult.OK) return;

        // Write a tiny header so decompression knows how to rebuild it,
        // then the packed bytes. THIS file is the small one (e.g. 16x smaller).
        using var fs = new FileStream(dialog.FileName, FileMode.Create);
        using var bw = new BinaryWriter(fs);
        bw.Write("ACMP");                                   // magic marker
        bw.Write(_lastResult.AlgorithmName);                // which codec
        bw.Write(_lastSettings!.StepSize);
        bw.Write(_lastSettings.QuantizationBits);
        bw.Write(_originalAudio!.SampleRate);
        bw.Write(_originalAudio.Channels);
        bw.Write(_lastResult.CompressedData.Length);
        bw.Write(_lastResult.CompressedData);               // the packed bits

        long size = new FileInfo(dialog.FileName).Length;
        _statusLabel.Text =
            $"حُفظ المضغوط: {Path.GetFileName(dialog.FileName)} — الحجم {size:N0} بايت " +
            $"(الأصلي {_lastResult.OriginalSizeBytes:N0})";
    }

    // ---- Save decompressed output as a playable WAV (requirements 5, 11) ----
    private void SaveDecompressed()
    {
        if (_lastResult is null || _originalAudio is null || _lastSettings is null) return;

        IAudioCodec codec = CodecFactory.Create(_lastResult.AlgorithmName);
        AudioData restored = codec.Decompress(_lastResult.CompressedData, _lastSettings, CancellationToken.None);

        // Write as 8-bit WAV: the compression algorithms produce 8-bit-quality
        // output at best, so writing 16-bit would be padding noise with zeros.
        // 8-bit also makes the saved file visibly smaller than the original.
        var output = new AudioData
        {
            Samples = restored.Samples,
            SampleRate = _originalAudio.SampleRate,
            Channels = _originalAudio.Channels,
            BitsPerSample = 8
        };

        using var dialog = new SaveFileDialog { Filter = "ملف WAV|*.wav", FileName = "restored_output.wav" };
        if (dialog.ShowDialog() != DialogResult.OK) return;

        _fileService.WriteSamples(dialog.FileName, output);
        long savedSize = new FileInfo(dialog.FileName).Length;
        _statusLabel.Text =
            $"حُفظ WAV المعاد: {Path.GetFileName(dialog.FileName)} — " +
            $"{savedSize:N0} بايت (الأصلي {_lastResult.OriginalSizeBytes:N0})";
    }

    // ---- Reset (requirement 9) ----
    private void ResetToOriginal()
    {
        if (_originalAudio is null) return;
        _waveform.SetSamples(_originalAudio.Samples);
        _reportBox.Clear();
        _progressBar.Value = 0;
        _saveButton.Enabled = false;
        _saveCompressedButton.Enabled = false;
        _lastResult = null;
        _lastSettings = null;
        _statusLabel.Text = "أُعيد ضبط القيم الأصلية.";
    }

    private void SetBusy(bool busy)
    {
        _compressButton.Enabled = !busy;
        _cancelButton.Enabled = busy;
        _algorithmCombo.Enabled = !busy;
        _stepSizeInput.Enabled = !busy;
        _bitsInput.Enabled = !busy;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        StopPlayback();
        _cts?.Cancel();
        base.OnFormClosing(e);
    }
}
