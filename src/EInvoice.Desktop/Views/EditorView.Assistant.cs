using System.Windows;
using System.Windows.Input;
using EInvoice.Core;
using EInvoice.Desktop.Resources;
using EInvoice.Desktop.Speech;

namespace EInvoice.Desktop.Views;

/// <summary>Input in the user's own words, typed or dictated.</summary>
public partial class EditorView
{
    private const string MicrophoneIcon = "\uE720";
    private const string StopIcon = "\uE71A";
    private const int HistoryLength = 6;

    private readonly Dictation dictation = new();
    private readonly CancellationTokenSource assistantCancellation = new();
    private readonly List<string> history = [];
    private Action? replyAction;

    private void InitializeAssistant()
    {
        AssistantBar.Show(App.Settings.GetAiKey() != null);
        Prompt.TextChanged += (_, _) => PromptPlaceholder.Show(Prompt.Text == "");
        Loaded += (_, _) =>
        {
            if (document.Buyer.Name == "")
                Prompt.Focus();
        };
    }

    private void Say(string text, string? actionLabel = null, Action? action = null)
    {
        Reply.Text = text;
        ReplyAction.Content = actionLabel;
        ReplyAction.Show(actionLabel != null);
        replyAction = action;
        ReplyRow.Show(true);
    }

    private void OnReplyAction(object sender, RoutedEventArgs e) => replyAction?.Invoke();

    private void OnPromptKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        OnSend(sender, e);
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        var text = Prompt.Text.Trim();
        if (text == "" || !SendButton.IsEnabled || App.Settings.GetAiKey() is not { } key)
            return;
        ElementExtensions.CommitFocusedField();
        SendButton.IsEnabled = MicrophoneButton.IsEnabled = false;
        Say(Strings.AssistantWorking);
        try
        {
            var customers = App.Store.Customers();
            var assistant = new GeminiAssistant(App.Http, key, App.Settings.AiModel);
            var proposal = await assistant.AskAsync(
                text, [.. history.TakeLast(HistoryLength)], document, company, customers, articles, App.Today, assistantCancellation.Token);
            if (!isClosed)
                ApplyProposal(text, proposal, customers);
        }
        catch (AssistantException exception)
        {
            Say(exception.Message);
        }
        catch (OperationCanceledException)
        {
            // The editor has been closed
        }
        catch (Exception exception)
        {
            App.Log(exception);
            Say(Strings.AssistantAnswerUnusable);
        }
        finally
        {
            SendButton.IsEnabled = MicrophoneButton.IsEnabled = true;
            Prompt.Focus();
        }
    }

    private void ApplyProposal(string text, Proposal proposal, List<Customer> customers)
    {
        var before = Json.Clone(document);
        ProposalApplier.Apply(proposal, document, company, customers);
        if (document.Lines.Count == 0)
            document.Lines.Add(NewLine());
        CurrentStep = FirstOpenStep();
        history.Add("User: " + text);
        history.Add("You: " + proposal.Reply);
        Prompt.Clear();
        Say(proposal.Reply, Strings.Undo, () =>
        {
            Restore(before);
            Say(Strings.ChangeUndone);
        });
    }

    private void Restore(BillingDocument previous)
    {
        document.Buyer = previous.Buyer;
        document.TaxCase = previous.TaxCase;
        document.IssueDate = previous.IssueDate;
        document.ServiceFrom = previous.ServiceFrom;
        document.ServiceTo = previous.ServiceTo;
        document.Days = previous.Days;
        document.Title = previous.Title;
        document.Intro = previous.Intro;
        document.Closing = previous.Closing;
        document.Lines.Clear();
        foreach (var line in previous.Lines)
            document.Lines.Add(line);
    }

    private async void OnMicrophone(object sender, RoutedEventArgs e)
    {
        MicrophoneButton.IsEnabled = false;
        try
        {
            if (dictation.IsRecording)
                await StopDictationAsync();
            else if (SpeechModel.IsInstalled || await DownloadSpeechModelAsync())
                StartDictation();
        }
        catch (OperationCanceledException)
        {
            // The editor has been closed
        }
        catch (InvalidOperationException exception)
        {
            Say(exception.Message);
        }
        catch (Exception exception)
        {
            App.Log(exception);
            Say(Strings.DictationFailed);
        }
        finally
        {
            MicrophoneButton.IsEnabled = true;
        }
    }

    /// <returns>True if the model is ready and the editor is still open.</returns>
    private async Task<bool> DownloadSpeechModelAsync()
    {
        if (!await App.Shell.AskAsync(Strings.DownloadSpeechModelQuestion, Strings.DownloadSpeechModelHint, Strings.Download))
            return false;
        var progress = new Progress<double>(share =>
        {
            if (!isClosed && !dictation.IsRecording)
                Say(Strings.DownloadingSpeechModel.With($"{share:P0}"));
        });
        await SpeechModel.DownloadAsync(progress, assistantCancellation.Token);
        return !isClosed;
    }

    private void StartDictation()
    {
        dictation.Start();
        MicrophoneButton.Content = StopIcon;
        MicrophoneButton.SetResourceReference(ForegroundProperty, "Bad");
        Say(Strings.Listening);
    }

    private async Task StopDictationAsync()
    {
        MicrophoneButton.Content = MicrophoneIcon;
        MicrophoneButton.ClearValue(ForegroundProperty);
        Say(Strings.Transcribing);
        var knownNames = App.Store.Customers().Select(c => c.Name).Concat(articles.Select(a => a.Name)).ToList();
        var text = await dictation.StopAsync(knownNames);
        if (isClosed)
            return;
        if (text == "")
        {
            Say(Strings.NothingUnderstood);
            return;
        }
        Prompt.Text = TextFormat.JoinFilled(" ", Prompt.Text, text);
        Prompt.CaretIndex = Prompt.Text.Length;
        Prompt.Focus();
        Say(Strings.CheckDictation);
    }
}
