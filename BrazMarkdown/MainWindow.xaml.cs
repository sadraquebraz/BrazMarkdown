using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using ICSharpCode.AvalonEdit.Rendering;
using Markdig;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace BrazMarkdown;

public partial class MainWindow : Window
{
    private static readonly IHighlightingDefinition DarkHighlighting = LoadHighlighting("BrazMarkdown.Resources.MarkdownDarcula.xshd");
    private static readonly IHighlightingDefinition LightHighlighting = LoadHighlighting("BrazMarkdown.Resources.MarkdownLight.xshd");

    private readonly MarkdownPipeline _pipeline;
    private readonly string? _initialFilePath;
    private readonly bool _isFirstWindow;
    private string? _currentFilePath;
    private bool _isDirty;
    private bool _webViewReady;
    private bool _suppressTextChanged;
    private int _slashStartOffset = -1;

    public MainWindow() : this(null)
    {
    }

    public MainWindow(string? initialFilePath)
    {
        InitializeComponent();
        _pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .Build();

        _initialFilePath = initialFilePath;
        _isFirstWindow = WindowManager.OpenWindows.Count == 0;
        WindowManager.Register(this);

        Editor.TextChanged += Editor_TextChanged;
        Editor.TextArea.PreviewKeyDown += TextArea_PreviewKeyDown;

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        Closed += (_, _) => WindowManager.Unregister(this);
    }

    private static IHighlightingDefinition LoadHighlighting(string resourceName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Recurso de highlighting não encontrado: {resourceName}");
        using var reader = new XmlTextReader(stream);
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BrazMarkdown", "WebView2");
        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
        await PreviewWebView.EnsureCoreWebView2Async(environment);
        _webViewReady = true;

        ApplyTheme();

        if (_initialFilePath is not null && File.Exists(_initialFilePath))
        {
            OpenFile(_initialFilePath);
            return;
        }

        if (_isFirstWindow)
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Length > 1 && File.Exists(args[1]))
            {
                OpenFile(args[1]);
                return;
            }
        }

        NovoDocumento();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (ctrl && shift && e.Key == Key.N) { NovaJanela(); e.Handled = true; }
        else if (ctrl && shift && e.Key == Key.O) { AbrirEmNovaJanela(); e.Handled = true; }
        else if (ctrl && shift && e.Key == Key.S) { SalvarComo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.N) { NovoDocumento(); e.Handled = true; }
        else if (ctrl && e.Key == Key.O) { AbrirArquivo(); e.Handled = true; }
        else if (ctrl && e.Key == Key.S) { Salvar(); e.Handled = true; }
    }

    private void Novo_Click(object sender, RoutedEventArgs e) => NovoDocumento();
    private void Abrir_Click(object sender, RoutedEventArgs e) => AbrirArquivo();
    private void Salvar_Click(object sender, RoutedEventArgs e) => Salvar();
    private void SalvarComo_Click(object sender, RoutedEventArgs e) => SalvarComo();
    private void Sair_Click(object sender, RoutedEventArgs e) => Close();

    private void NovaJanela_Click(object sender, RoutedEventArgs e) => NovaJanela();
    private void AbrirNovaJanela_Click(object sender, RoutedEventArgs e) => AbrirEmNovaJanela();
    private void Sobre_Click(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private void ThemeLight_Click(object sender, RoutedEventArgs e) => SetTheme(AppTheme.Light);
    private void ThemeDark_Click(object sender, RoutedEventArgs e) => SetTheme(AppTheme.Dark);

    private static void SetTheme(AppTheme theme)
    {
        AppSettings.Theme = theme;
        foreach (var window in WindowManager.OpenWindows)
        {
            window.ApplyTheme();
        }
    }

    private void ApplyTheme()
    {
        var isDark = AppSettings.Theme == AppTheme.Dark;
        MenuThemeDark.IsChecked = isDark;
        MenuThemeLight.IsChecked = !isDark;

        if (isDark)
        {
            Editor.Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x2B));
            Editor.Foreground = new SolidColorBrush(Color.FromRgb(0xA9, 0xB7, 0xC6));
            Editor.LineNumbersForeground = new SolidColorBrush(Color.FromRgb(0x60, 0x60, 0x60));
            Editor.TextArea.SelectionBrush = new SolidColorBrush(Color.FromArgb(0x60, 0x21, 0x4A, 0x80));
            Editor.TextArea.Caret.CaretBrush = Brushes.White;
            Editor.SyntaxHighlighting = DarkHighlighting;
        }
        else
        {
            Editor.Background = Brushes.White;
            Editor.Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F));
            Editor.LineNumbersForeground = new SolidColorBrush(Color.FromRgb(0xA0, 0xA0, 0xA0));
            Editor.TextArea.SelectionBrush = new SolidColorBrush(Color.FromArgb(0x60, 0xAD, 0xD6, 0xFF));
            Editor.TextArea.Caret.CaretBrush = Brushes.Black;
            Editor.SyntaxHighlighting = LightHighlighting;
        }

        UpdatePreview();
    }

    private static void NovaJanela() => WindowManager.CreateWindow();

    private static void AbrirEmNovaJanela()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Arquivos Markdown (*.md;*.markdown)|*.md;*.markdown|Todos os arquivos (*.*)|*.*",
            Title = "Abrir arquivo Markdown em nova janela"
        };

        if (dialog.ShowDialog() == true)
        {
            WindowManager.CreateWindow(dialog.FileName);
        }
    }

    private void MenuJanela_SubmenuOpened(object sender, RoutedEventArgs e)
    {
        var antigos = MenuJanela.Items.OfType<MenuItem>().Where(m => Equals(m.Tag, "WindowEntry")).ToList();
        foreach (var item in antigos)
        {
            MenuJanela.Items.Remove(item);
        }

        foreach (var window in WindowManager.OpenWindows)
        {
            var item = new MenuItem
            {
                Header = window.Title,
                Tag = "WindowEntry",
                IsChecked = ReferenceEquals(window, this)
            };
            item.Click += (_, _) =>
            {
                if (window.WindowState == WindowState.Minimized)
                {
                    window.WindowState = WindowState.Normal;
                }
                window.Activate();
            };
            MenuJanela.Items.Add(item);
        }
    }

    private void ViewSplit_Click(object sender, RoutedEventArgs e) => SetViewMode(editor: true, preview: true);
    private void ViewEditorOnly_Click(object sender, RoutedEventArgs e) => SetViewMode(editor: true, preview: false);
    private void ViewPreviewOnly_Click(object sender, RoutedEventArgs e) => SetViewMode(editor: false, preview: true);

    private void SetViewMode(bool editor, bool preview)
    {
        MenuViewSplit.IsChecked = editor && preview;
        MenuViewEditor.IsChecked = editor && !preview;
        MenuViewPreview.IsChecked = preview && !editor;

        ((Grid)Editor.Parent).Visibility = editor ? Visibility.Visible : Visibility.Collapsed;
        PreviewWebView.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
        Splitter.Visibility = (editor && preview) ? Visibility.Visible : Visibility.Collapsed;

        EditorColumn.Width = editor ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        PreviewColumn.Width = preview ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        if (preview) UpdatePreview();
    }

    private void Editor_TextChanged(object? sender, EventArgs e)
    {
        HandleSlashMenu();

        if (_suppressTextChanged) return;
        _isDirty = true;
        AtualizarTitulo();
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (!_webViewReady) return;
        var html = Markdown.ToHtml(Editor.Text, _pipeline);
        PreviewWebView.NavigateToString(BuildHtmlDocument(html, AppSettings.Theme));
    }

    private static string BuildHtmlDocument(string bodyHtml, AppTheme theme) => theme == AppTheme.Dark
        ? BuildHtmlDocument(bodyHtml, background: "#0d1117", text: "#c9d1d9", heading: "#f0f6fc",
            border: "#30363d", codeBg: "#161b22", codeText: "#c9d1d9", quoteText: "#8b949e", link: "#58a6ff",
            tableHeaderBg: "#161b22")
        : BuildHtmlDocument(bodyHtml, background: "#ffffff", text: "#1f2328", heading: "#1f2328",
            border: "#d0d7de", codeBg: "#f6f8fa", codeText: "#1f2328", quoteText: "#59636e", link: "#0969da",
            tableHeaderBg: "#f6f8fa");

    private static string BuildHtmlDocument(string bodyHtml, string background, string text, string heading,
        string border, string codeBg, string codeText, string quoteText, string link, string tableHeaderBg) => $$"""
        <!DOCTYPE html>
        <html lang="pt-br">
        <head>
        <meta charset="utf-8" />
        <style>
            body {
                font-family: -apple-system, "Segoe UI", Helvetica, Arial, sans-serif;
                font-size: 15px;
                line-height: 1.6;
                color: {{text}};
                background-color: {{background}};
                max-width: 900px;
                margin: 0 auto;
                padding: 24px 32px 64px;
            }
            h1, h2, h3, h4, h5, h6 { font-weight: 600; margin-top: 24px; margin-bottom: 12px; color: {{heading}}; }
            h1 { font-size: 2em; border-bottom: 1px solid {{border}}; padding-bottom: 8px; }
            h2 { font-size: 1.5em; border-bottom: 1px solid {{border}}; padding-bottom: 6px; }
            code {
                background-color: {{codeBg}};
                color: {{codeText}};
                border-radius: 4px;
                padding: 2px 6px;
                font-family: Consolas, "Courier New", monospace;
                font-size: 0.9em;
            }
            pre {
                background-color: {{codeBg}};
                color: {{codeText}};
                border-radius: 6px;
                padding: 14px;
                overflow-x: auto;
            }
            pre code { background: none; padding: 0; color: inherit; }
            blockquote {
                border-left: 4px solid {{border}};
                margin: 0 0 16px;
                padding: 0 14px;
                color: {{quoteText}};
            }
            table {
                border-collapse: collapse;
                width: 100%;
                margin-bottom: 16px;
            }
            th, td { border: 1px solid {{border}}; padding: 6px 12px; }
            th { background-color: {{tableHeaderBg}}; color: {{heading}}; }
            td { color: {{text}}; }
            img { max-width: 100%; }
            a { color: {{link}}; }
            hr { border: none; border-top: 1px solid {{border}}; margin: 24px 0; }
        </style>
        </head>
        <body>
        {{bodyHtml}}
        </body>
        </html>
        """;

    private void NovoDocumento()
    {
        if (!ConfirmarDescartarAlteracoes()) return;

        _suppressTextChanged = true;
        Editor.Text = string.Empty;
        Editor.Document.UndoStack.ClearAll();
        _suppressTextChanged = false;

        _currentFilePath = null;
        _isDirty = false;
        AtualizarTitulo();
        UpdatePreview();
        StatusText.Text = "Novo documento";
    }

    private void AbrirArquivo()
    {
        if (!ConfirmarDescartarAlteracoes()) return;

        var dialog = new OpenFileDialog
        {
            Filter = "Arquivos Markdown (*.md;*.markdown)|*.md;*.markdown|Todos os arquivos (*.*)|*.*",
            Title = "Abrir arquivo Markdown"
        };

        if (dialog.ShowDialog(this) == true)
        {
            OpenFile(dialog.FileName);
        }
    }

    private void OpenFile(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            _suppressTextChanged = true;
            Editor.Text = text;
            Editor.Document.UndoStack.ClearAll();
            _suppressTextChanged = false;

            _currentFilePath = path;
            _isDirty = false;
            AtualizarTitulo();
            UpdatePreview();
            StatusText.Text = $"Aberto: {path}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível abrir o arquivo:\n{ex.Message}", "BRAZ MARKDOWN",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Salvar()
    {
        if (_currentFilePath is null)
        {
            SalvarComo();
            return;
        }

        SaveToPath(_currentFilePath);
    }

    private void SalvarComo()
    {
        var dialog = new SaveFileDialog
        {
            Filter = "Arquivos Markdown (*.md)|*.md|Todos os arquivos (*.*)|*.*",
            Title = "Salvar arquivo Markdown",
            FileName = _currentFilePath is null ? "documento.md" : Path.GetFileName(_currentFilePath)
        };

        if (dialog.ShowDialog(this) == true)
        {
            SaveToPath(dialog.FileName);
        }
    }

    private void SaveToPath(string path)
    {
        try
        {
            File.WriteAllText(path, Editor.Text);
            _currentFilePath = path;
            _isDirty = false;
            AtualizarTitulo();
            StatusText.Text = $"Salvo: {path}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Não foi possível salvar o arquivo:\n{ex.Message}", "BRAZ MARKDOWN",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool ConfirmarDescartarAlteracoes()
    {
        if (!_isDirty) return true;

        var result = MessageBox.Show(this,
            "Há alterações não salvas. Deseja salvar antes de continuar?",
            "BRAZ MARKDOWN", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);

        if (result == MessageBoxResult.Cancel) return false;
        if (result == MessageBoxResult.Yes) Salvar();
        return !_isDirty || result == MessageBoxResult.No;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!ConfirmarDescartarAlteracoes())
        {
            e.Cancel = true;
        }
    }

    private void AtualizarTitulo()
    {
        var nome = _currentFilePath is null ? "Sem título" : Path.GetFileName(_currentFilePath);
        var marcador = _isDirty ? "*" : "";
        Title = $"BRAZ MARKDOWN - {nome}{marcador}";
    }

    // --- Menu "/" de inserção rápida de markdown (estilo Notion) ---

    private void TextArea_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!SlashPopup.IsOpen) return;

        if (e.Key == Key.Down) { MoveSlashSelection(1); e.Handled = true; }
        else if (e.Key == Key.Up) { MoveSlashSelection(-1); e.Handled = true; }
        else if (e.Key == Key.Enter || e.Key == Key.Tab) { InsertSelectedSlashCommand(); e.Handled = true; }
        else if (e.Key == Key.Escape) { CloseSlashMenu(); e.Handled = true; }
    }

    private void SlashListBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => InsertSelectedSlashCommand();

    private void HandleSlashMenu()
    {
        var caret = Editor.CaretOffset;

        if (_slashStartOffset == -1)
        {
            if (caret >= 1 && Editor.Document.GetCharAt(caret - 1) == '/')
            {
                var before = caret >= 2 ? Editor.Document.GetCharAt(caret - 2) : '\n';
                if (before == '\n' || char.IsWhiteSpace(before))
                {
                    OpenSlashMenu(caret - 1);
                }
            }
            return;
        }

        if (_slashStartOffset >= Editor.Document.TextLength ||
            Editor.Document.GetCharAt(_slashStartOffset) != '/' ||
            caret <= _slashStartOffset)
        {
            CloseSlashMenu();
            return;
        }

        var query = Editor.Document.GetText(_slashStartOffset + 1, caret - _slashStartOffset - 1);
        if (query.Contains('\n'))
        {
            CloseSlashMenu();
            return;
        }

        ApplySlashFilter(query);
        PositionSlashPopup();
    }

    private void OpenSlashMenu(int slashOffset)
    {
        _slashStartOffset = slashOffset;
        ApplySlashFilter(string.Empty);
        PositionSlashPopup();
        SlashPopup.IsOpen = true;
    }

    private void ApplySlashFilter(string query)
    {
        var filtered = MarkdownSnippets.All.Where(c => c.Matches(query)).ToList();
        SlashListBox.ItemsSource = filtered;
        SlashEmptyText.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (filtered.Count > 0)
        {
            SlashListBox.SelectedIndex = 0;
        }
    }

    private void PositionSlashPopup()
    {
        var textView = Editor.TextArea.TextView;
        var caretPosition = Editor.TextArea.Caret.Position;
        var visualPosition = textView.GetVisualPosition(caretPosition, VisualYPosition.LineBottom);

        SlashPopup.PlacementTarget = textView;
        SlashPopup.HorizontalOffset = visualPosition.X;
        SlashPopup.VerticalOffset = visualPosition.Y;
    }

    private void MoveSlashSelection(int delta)
    {
        if (SlashListBox.Items.Count == 0) return;

        var newIndex = SlashListBox.SelectedIndex + delta;
        if (newIndex < 0) newIndex = SlashListBox.Items.Count - 1;
        if (newIndex >= SlashListBox.Items.Count) newIndex = 0;

        SlashListBox.SelectedIndex = newIndex;
        SlashListBox.ScrollIntoView(SlashListBox.SelectedItem);
    }

    private void CloseSlashMenu()
    {
        SlashPopup.IsOpen = false;
        _slashStartOffset = -1;
    }

    private void InsertSelectedSlashCommand()
    {
        if (SlashListBox.SelectedItem is not SlashCommand command)
        {
            CloseSlashMenu();
            return;
        }

        var start = _slashStartOffset;
        var caret = Editor.CaretOffset;
        CloseSlashMenu();

        Editor.Document.Replace(start, caret - start, command.InsertText);
        Editor.CaretOffset = start + command.InsertText.Length - command.CaretOffsetFromEnd;
        Editor.Focus();
    }
}
