using System.IO;
using Afterlife.Core;
using Afterlife.Infrastructure;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace Afterlife.App.ViewModels;

/// <summary>The selection is a preview until the user applies it. Export always uses the preview.</summary>
public sealed partial class LanguageSelectionVm : ObservableObject
{
    private UiLanguage _saved;

    public LanguageSelectionVm(string? savedCode = null)
    {
        _saved = Languages.All.FirstOrDefault(l => l.Code == savedCode) ?? Languages.Current;
        _selected = _saved;
    }

    public IReadOnlyList<UiLanguage> Choices => Languages.All;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UseLanguageCommand), nameof(ExportLanguageCommand))]
    [NotifyPropertyChangedFor(nameof(Credits))]
    private UiLanguage? _selected;

    [ObservableProperty] private string? _feedback;
    [ObservableProperty] private Tone _feedbackTone;

    partial void OnSelectedChanged(UiLanguage? value) => Feedback = null;

    public string? Credits => Selected switch
    {
        null => null,
        { Credits.Length: > 0 } item => I18n.Format($"Translation credits · {string.Join(" · ", item.Credits)}"),
        { Code: "en" } => I18n.Text("English is the original language."),
        { Reviewed: false } => I18n.Text("Translation credits · Awaiting community review"),
        _ => I18n.Text("Reviewed by the community.")
    };

    public string NextStart => _saved.Code == Languages.Current.Code
        ? I18n.Text("Changes take effect when you restart AFTERLIFE.")
        : I18n.Format($"Restart AFTERLIFE to switch to {_saved.Name}.");

    private bool CanUse => Selected is not null && Selected.Code != _saved.Code;
    private bool CanExport => Selected is not null;

    [RelayCommand(CanExecute = nameof(CanUse))]
    private void UseLanguage()
    {
        if (Selected is not { } choice) return;
        try
        {
            AppSettings.SaveLanguage(choice.Code);
            _saved = choice;
            UseLanguageCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(NextStart));
            FeedbackTone = Tone.Ok;
            Feedback = choice.Code == Languages.Current.Code
                ? I18n.Text("Keeping the current language.") : I18n.Text("Language preference saved.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FeedbackTone = Tone.Block;
            Feedback = I18n.Text("Could not save your language preference. Check your settings folder.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void ExportLanguage()
    {
        if (Selected is not { } choice) return;
        var dialog = new SaveFileDialog
        {
            Title = I18n.Text("Export for review"),
            FileName = $"AFTERLIFE-{choice.Code}-review.html",
            Filter = "HTML (*.html)|*.html",
            DefaultExt = ".html",
            AddExtension = true
        };
        try
        {
            if (dialog.ShowDialog() != true) return;
            Languages.Export(choice.Code, dialog.FileName);
            FeedbackTone = Tone.Ok;
            Feedback = I18n.Text("Review file saved. Open it in your browser to edit the translation offline.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            FeedbackTone = Tone.Block;
            Feedback = I18n.Text("Could not save the review file. Choose another folder and try again.");
        }
    }
}
