using System.Windows;
using System.Windows.Controls;
using EInvoice.Core;
using EInvoice.Desktop.Resources;

namespace EInvoice.Desktop.Views;

/// <summary>Steps of the simple mode, the summary and hints about missing information.</summary>
public partial class EditorView
{
    private enum Step { Customer, Lines, Dates, Check }

    private record SummaryRow(string Title, string Text, string Problem, Action Change)
    {
        public bool HasProblem => Problem != "";
        public string ChangeName => Strings.ChangeNamed.With(Title);
    }

    private static bool IsSimple => App.Settings.SimpleEditor;

    private Step CurrentStep
    {
        get => (Step)Steps.SelectedIndex;
        set => Steps.SelectedIndex = (int)value;
    }

    private void InitializeSteps()
    {
        Steps.ItemsSource = new[] { Strings.StepCustomer, Strings.StepLines, Strings.StepDates, Strings.StepCheck };
        ModeBox.ItemsSource = new[] { Strings.ModeSimple, Strings.ModeExpert };
        CurrentStep = HasInput ? FirstOpenStep() : Step.Customer;
        ModeBox.SelectedIndex = IsSimple ? 0 : 1;
    }

    private static bool IsCompanyIssue(Issue issue) =>
        !issue.Field.StartsWith(Core.Issue.BuyerPrefix, StringComparison.Ordinal)
        && issue.Field is not (Core.Issue.LinesField or "ServiceTo" or "Days" or "IssueDate" or "TaxCase");

    private static Step StepOf(Issue issue)
    {
        if (issue.Field.StartsWith(Core.Issue.BuyerPrefix, StringComparison.Ordinal))
            return Step.Customer;
        if (issue.Field == Core.Issue.LinesField)
            return Step.Lines;
        return IsCompanyIssue(issue) ? Step.Check : Step.Dates;
    }

    private Step FirstOpenStep() => GetIssues().Where(i => i.Blocking).Select(StepOf).DefaultIfEmpty(Step.Check).Min();

    private List<Issue> GetIssues()
    {
        var issues = Validator.Document(document, company, document.Format);
        var buyer = document.Buyer;
        if (buyer.Name == "" && buyer.Street == "" && buyer.City == "")
        {
            // Nothing entered at all: one hint instead of one for every empty field
            issues.RemoveAll(i => StepOf(i) == Step.Customer);
            issues.Insert(0, new("Buyer.Name", IsSimple ? Strings.ChooseOrCreateCustomer : Strings.CustomerMissing));
        }
        return issues;
    }

    private void ShowSummary()
    {
        var totals = TaxRules.Calculate(document, company);
        bool showsVat = TaxRules.ShowsVat(document, company);
        var issues = GetIssues();

        customerPicker.Show(document.Buyer.Name);
        if (document.Buyer.Name != "")
            CustomerFields.Show(true);
        if (issues.Any(i => i.Field == "Buyer.VatId"))
            MoreCustomerFields.IsExpanded = true;
        SmallBusinessHint.Show(TaxRules.IsSmallBusinessExempt(document, company));
        LinesList.Tag = showsVat; // Controls the visibility of the VAT column
        Total.Text = German.Euro(totals.Gross);
        TotalNote.Text = showsVat ? Strings.IncludingVat.With(German.Euro(totals.Tax)) : Strings.WithoutVat;

        // In simple mode the hint only appears after "Next" and disappears as soon as the step is complete
        if (!IsSimple)
            ShowMissing(issues);
        else if (!issues.Any(i => i.Blocking && StepOf(i) == CurrentStep))
            ShowMissing([]);

        SummaryRows.ItemsSource = CreateSummary(issues).ToList();
    }

    private IEnumerable<SummaryRow> CreateSummary(List<Issue> issues)
    {
        string Problems(Step step) => string.Join("\n", issues.Where(i => StepOf(i) == step).Select(i => i.Message));
        SummaryRow Row(Step step, string title, string text) => new(title, text, Problems(step), () => CurrentStep = step);

        var buyer = document.Buyer;
        var address = TextFormat.JoinFilled(", ", buyer.Name, buyer.Street, $"{buyer.Zip} {buyer.City}");
        yield return Row(Step.Customer, Strings.Customer, buyer.Name == "" ? Strings.NoCustomerYet : address);

        var lines = document.FilledLines.Select(l => $"{German.Number(l.Quantity)} {l.Unit} {l.Name}, {German.Euro(l.Net)}").ToList();
        yield return Row(Step.Lines, Strings.Lines, lines.Count == 0 ? Strings.NoLineYet : string.Join("\n", lines));

        var term = $"{DaysField.Header}: {document.Days}";
        var dates = series != null ? term : $"{IssueDateField.Header}: {German.Date(document.IssueDate)}, {term}";
        yield return Row(Step.Dates, Strings.DatesAndTexts, dates);

        if (issues.Any(IsCompanyIssue))
            yield return new(Strings.YourCompany, company.Name, Problems(Step.Check), () => App.Shell.Go(Section.Settings));
    }

    private void ShowMissing(List<Issue> issues)
    {
        Missing.Text = issues.Count switch
        {
            0 => "",
            1 => issues[0].Message,
            _ => Strings.AndMore.With(issues[0].Message, issues.Count - 1),
        };
        Missing.ToolTip = issues.Count == 0 ? null : string.Join("\n", issues.Select(i => i.Message));
    }

    private void ArrangePanels()
    {
        if (Steps.SelectedIndex < 0)
            return;
        ElementExtensions.CommitFocusedField();
        var step = CurrentStep;
        CustomerHeading.Text = !IsSimple ? Strings.Customer : isQuote ? Strings.QuoteForWhom : Strings.InvoiceForWhom;
        LinesHeading.Text = !IsSimple ? Strings.Lines : isQuote ? Strings.WhatDoYouOffer : Strings.WhatDoYouBill;

        Steps.Show(IsSimple);
        CustomerPanel.Show(!IsSimple || step == Step.Customer);
        LinesPanel.Show(!IsSimple || step == Step.Lines);
        DatesPanel.Show(!IsSimple || step == Step.Dates);
        CheckPanel.Show(IsSimple && step == Step.Check);

        FormatBox.Show(!IsSimple && !isQuote);
        BackButton.Show(IsSimple && step > Step.Customer);
        NextButton.Show(IsSimple && step < Step.Check);
        IssueButton.Show(!IsSimple || step == Step.Check);
        ShowMissing([]);
        Scroll.ScrollToTop();
        ShowSummary();
    }

    private void OnModeChanged(object sender, SelectionChangedEventArgs e)
    {
        bool simple = ModeBox.SelectedIndex == 0;
        if (simple != IsSimple)
        {
            App.Settings.SimpleEditor = simple;
            App.Settings.Save();
            if (simple)
                CurrentStep = HasInput ? FirstOpenStep() : Step.Customer;
        }
        ArrangePanels();
    }

    private void OnStepChanged(object sender, SelectionChangedEventArgs e) => ArrangePanels();

    private void OnNext(object sender, RoutedEventArgs e)
    {
        ElementExtensions.CommitFocusedField();
        var open = GetIssues().Where(i => i.Blocking && StepOf(i) == CurrentStep).ToList();
        if (open.Count == 0)
            CurrentStep++;
        else
            ShowMissing(open);
    }

    private void OnBack(object sender, RoutedEventArgs e) => CurrentStep--;

    private void OnChangeSummaryRow(object sender, RoutedEventArgs e) => sender.Item<SummaryRow>().Change();
}
