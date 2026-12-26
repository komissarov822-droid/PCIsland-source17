using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Island
{
    readonly StackPanel speakers = new() { HorizontalAlignment = HorizontalAlignment.Center };
    readonly TextBlock teamSpeakState = Text(12);
    string[] talkers = Array.Empty<string>();
    bool pluginConnected;
    readonly System.Collections.Generic.List<(string text, Color color)> channelEvents = new();
    string speakersKey = "";

    void InitTeamSpeak()
    {
        teamSpeakState.TextAlignment = TextAlignment.Left;
        Row(options, "TeamSpeak 3", teamSpeakState,
            ("Включить", () => Set(() => prefs.TeamSpeak = true)), ("Выключить", () => Set(() => prefs.TeamSpeak = false)));
        // только после запуска диспетчера: из конструктора await вернулся бы в фоновый поток и уронил приложение
        Loaded += (_, _) => ListenTeamSpeak();
    }

    // плагин присылает полный список говорящих при изменении и раз в секунду
    async void ListenTeamSpeak()
    {
        while (true)
        {
            try
            {
                using var pipe = new NamedPipeServerStream("PCIsland.TeamSpeak", PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                pluginConnected = true; RenderSpeakers();
                using var reader = new StreamReader(pipe);
                while (true)
                {
                    using var timeout = new CancellationTokenSource(3000);
                    var line = await reader.ReadLineAsync(timeout.Token);
                    if (line == null) break;
                    var parts = line.Split('\t');
                    if (parts[0] == "E" && parts.Length == 3) { ShowChannelEvent(parts[1], parts[2]); continue; }
                    talkers = parts.Skip(1).ToArray();
                    RenderSpeakers();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { status.Text = "TeamSpeak: " + e.Message; }
            pluginConnected = false; talkers = Array.Empty<string>(); RenderSpeakers();
            await Task.Delay(500);
        }
    }

    async void ShowChannelEvent(string kind, string name)
    {
        var (action, color) = kind switch
        {
            "j" => ("зашёл в канал", Colors.DeepSkyBlue),
            "l" => ("вышел из канала", Colors.Orange),
            "d" => ("отключился", Colors.Tomato),
            "t" => ("отключён: потеря связи", Colors.Tomato),
            "k" => ("кикнут из канала", Colors.Tomato),
            "s" => ("кикнут с сервера", Colors.Tomato),
            _ => ("забанен", Colors.Tomato)
        };
        var item = ($"{name} {action}", color);
        channelEvents.Add(item);
        if (channelEvents.Count > 4) channelEvents.RemoveAt(0);
        RenderSpeakers();
        await Task.Delay(3000);
        channelEvents.Remove(item);
        RenderSpeakers();
    }

    void RenderSpeakers()
    {
        teamSpeakState.Text = !prefs.TeamSpeak ? "○ Интеграция выключена" : pluginConnected ? "● Плагин подключён" : "○ Плагин не подключён";
        teamSpeakState.Foreground = prefs.TeamSpeak && pluginConnected ? Brushes.LimeGreen : Brushes.Gray;
        var names = prefs.TeamSpeak ? talkers : Array.Empty<string>();
        speakers.Opacity = capsule.Opacity;
        var notices = prefs.TeamSpeak ? channelEvents.ToArray() : Array.Empty<(string text, Color color)>();
        string key = string.Join("\t", names) + "|" + string.Join("\t", notices.Select(x => x.text)) + prefs.Theme + prefs.Glass + prefs.Scale;
        if (key == speakersKey) return;
        speakersKey = key;
        speakers.Children.Clear();
        speakers.LayoutTransform = new ScaleTransform(prefs.Scale, prefs.Scale);
        var rows = names.Take(6).Concat(names.Length > 6 ? new[] { $"ещё {names.Length - 6}" } : Array.Empty<string>())
            .Select(x => (text: x, color: Colors.LimeGreen)).Concat(notices);
        foreach (var (name, color) in rows)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(color),
                Margin = new(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = name, Foreground = Brushes.White, FontSize = 13, MaxWidth = 320,
                TextTrimming = TextTrimming.CharacterEllipsis });
            speakers.Children.Add(new Border { Child = row, Background = capsule.Background, BorderBrush = capsule.BorderBrush,
                BorderThickness = capsule.BorderThickness, CornerRadius = new(12), Padding = new(10, 4, 12, 4),
                Margin = new(0, 5, 0, 0), HorizontalAlignment = HorizontalAlignment.Left });
        }
    }
}
