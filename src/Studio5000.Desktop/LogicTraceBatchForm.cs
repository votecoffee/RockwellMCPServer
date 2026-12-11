using System.Globalization;
using Studio5000.Client;
using Studio5000.Core;

namespace Studio5000.Desktop;

internal sealed class LogicTraceBatchForm : WorkspaceForm
{
    private sealed record Page(LogicTraceRequest Query, LogicTraceReport Report);

    private readonly ServiceClient client;
    private readonly ProjectInfo project;
    private readonly DataGridView queries = Grid();
    private readonly DataGridView usages = Grid(readOnly: true);
    private readonly DataGridView dependencies = Grid(readOnly: true);
    private readonly TextBox diagnostics = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
    private readonly ComboBox results = new() { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Trace result" };
    private readonly NumericUpDown pageSize = new() { Minimum = 1, Maximum = 50, Value = 20, Width = 62, AccessibleName = "Rows per page" };
    private readonly Button run = new() { Text = "Trace batch", AutoSize = true };
    private readonly Button nextUsages = new() { Text = "Next usages", AutoSize = true };
    private readonly Button nextDependencies = new() { Text = "Next dependencies", AutoSize = true };
    private readonly Button reset = new() { Text = "First pages", AutoSize = true };
    private readonly Button openRung = new() { Text = "Open saved rung…", AutoSize = true };
    private readonly Button openDependencyRung = new() { Text = "Open saved rung…", AutoSize = true };
    private readonly Label summary = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Padding = new(4, 5, 4, 0) };
    private readonly Label status = new() { Dock = DockStyle.Fill, AutoEllipsis = true, Padding = new(4) };
    private Page[] pages = [];
    private bool busy;
    private string Route => $"/api/projects/{Uri.EscapeDataString(project.Id)}/logic/trace";

    internal LogicTraceBatchForm(ServiceClient client, ProjectInfo project, string tagName, string programName)
    {
        this.client = client;
        this.project = project;
        Text = "Batch logic trace";
        Size = new(1060, 780);
        MinimumSize = new(920, 720);
        Font = new("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterParent;

        queries.AccessibleName = "Trace queries";
        queries.RowHeadersVisible = true;
        queries.RowHeadersWidth = 42;
        queries.Columns.AddRange(TextColumn("Tag or member/bit", weight: 33),
            TextColumn("Program (blank = controller)", weight: 32), Choice("Direction", ["both", "upstream", "downstream"]),
            TextColumn("Depth", weight: 9), Choice("Role", ["all", "read", "write", "unknown"]));
        for (var index = 0; index < 8; index++)
        {
            var row = queries.Rows[queries.Rows.Add(index == 0 ? tagName : "", index == 0 ? programName : "", "both", "1", "all")];
            row.HeaderCell.Value = (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        usages.Columns.AddRange(TextColumn("Role", nameof(LogicUsage.Role), 12), TextColumn("Instruction", nameof(LogicUsage.Instruction), 14),
            TextColumn("Operand", nameof(LogicUsage.Operand), 22), TextColumn("Owner", nameof(LogicUsage.Owner), 26),
            TextColumn("Source XPath", nameof(LogicUsage.SourceXPath), 35));
        dependencies.Columns.AddRange(TextColumn("From", nameof(LogicDependency.From), 25), TextColumn("To", nameof(LogicDependency.To), 25),
            TextColumn("Mapping", nameof(LogicDependency.Mapping), 16), TextColumn("Source XPath", nameof(LogicDependency.SourceXPath), 34));
        var tabs = new TabControl { Dock = DockStyle.Fill };
        foreach (var (title, child) in new (string, Control)[] { ("Usages", usages), ("Dependencies", dependencies), ("Diagnostics", diagnostics) })
        {
            var tab = new TabPage(title); tab.Controls.Add(child); tabs.TabPages.Add(tab);
        }
        WireRungAction(tabs.TabPages[0], usages, openRung, () =>
            SelectedRung is { } usage ? new LadderForm(client, project, usage) : null);
        WireRungAction(tabs.TabPages[1], dependencies, openDependencyRung, () =>
            SelectedDependencyRung is { } path ? new LadderForm(client, project, path) : null);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new(12), ColumnCount = 1, RowCount = 8 };
        foreach (var height in new[] { 29, 27, 246, 42, 40, 32 }) layout.RowStyles.Add(new(SizeType.Absolute, height));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.Absolute, 48));
        layout.Controls.Add(new Label { Dock = DockStyle.Fill, Text = $"{project.Name}  •  Saved revision {project.Revision}", AutoEllipsis = true });
        layout.Controls.Add(new TextBox { Text = project.CurrentSha256, AccessibleName = "Saved SHA-256", ReadOnly = true, Dock = DockStyle.Fill });
        layout.Controls.Add(queries);
        layout.Controls.Add(Bar(run, new Label { Text = "Rows per result page", AutoSize = true, Padding = new(8, 7, 0, 0) },
            pageSize, new Label { Text = "Fill up to eight rows.", AutoSize = true, Padding = new(8, 7, 0, 0) }));
        layout.Controls.Add(Bar(results, nextUsages, nextDependencies, reset));
        layout.Controls.Add(summary);
        layout.Controls.Add(tabs);
        layout.Controls.Add(status);
        Controls.Add(layout);

        run.Click += async (_, _) => await RunAsync(TraceBatchAsync);
        results.SelectedIndexChanged += (_, _) => DisplaySelected();
        nextUsages.Click += async (_, _) => await RunAsync(() => MoveAsync(usage: true, first: false));
        nextDependencies.Click += async (_, _) => await RunAsync(() => MoveAsync(usage: false, first: false));
        reset.Click += async (_, _) => await RunAsync(() => MoveAsync(usage: false, first: true));
        Shown += (_, _) => queries.Focus();
        DisplaySelected();
    }

    private static DataGridView Grid(bool readOnly = false) => new()
    {
        Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        ShowEditingIcon = false, ReadOnly = readOnly, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window
    };
    private static DataGridViewTextBoxColumn TextColumn(string label, string property = "", float weight = 16) => new()
        { HeaderText = label, DataPropertyName = property, SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = weight };
    private static DataGridViewComboBoxColumn Choice(string label, string[] items)
    {
        var column = new DataGridViewComboBoxColumn { HeaderText = label, FlatStyle = FlatStyle.Flat, FillWeight = 16 };
        column.Items.AddRange(items);
        return column;
    }
    private static FlowLayoutPanel Bar(params Control[] controls)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        panel.Controls.AddRange(controls);
        return panel;
    }

    private void WireRungAction(TabPage tab, DataGridView grid, Button button, Func<LadderForm?> createLadder)
    {
        var actions = Bar(button);
        actions.Dock = DockStyle.Bottom;
        actions.Height = 36;
        tab.Controls.Add(actions);
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.CurrentCellChanged += (_, _) => UpdateActions();
        button.Click += async (_, _) => await RunAsync(() => OpenRungAsync(createLadder()));
        grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.CurrentCell?.RowIndex == e.RowIndex && button.Enabled)
                await RunAsync(() => OpenRungAsync(createLadder()));
        };
    }

    private LogicTraceRequest[] ReadQueries()
    {
        if (!queries.EndEdit()) throw new InvalidOperationException("Finish editing the selected cell.");
        var selected = new List<LogicTraceRequest>();
        foreach (DataGridViewRow row in queries.Rows)
        {
            string Value(int column) => Convert.ToString(row.Cells[column].Value, CultureInfo.InvariantCulture)?.Trim() ?? "";
            var tagName = Value(0);
            var scope = Value(1);
            if (tagName.Length == 0)
            {
                if (scope.Length > 0) throw new InvalidOperationException($"Row {row.Index + 1} needs a tag name.");
                continue;
            }
            if (!int.TryParse(Value(3), NumberStyles.None, CultureInfo.InvariantCulture, out var depth) || depth is < 0 or > 8)
                throw new InvalidOperationException($"Row {row.Index + 1} needs a depth from 0 through 8.");
            selected.Add(new(project.CurrentSha256, tagName, scope.Length == 0 ? null : scope, Value(2), depth,
                Limit: (int)pageSize.Value, DependencyLimit: (int)pageSize.Value, Role: Value(4)));
        }
        if (selected.Count == 0) throw new InvalidOperationException("Enter at least one tag or member to trace.");
        return selected.ToArray();
    }

    private async Task TraceBatchAsync()
    {
        var selected = ReadQueries();
        var response = await client.PostAsync<LogicTraceBatchReport>(Route + "/batch", new LogicTraceBatchRequest(selected));
        if (IsDisposed) return;
        if (response.ProjectId != project.Id || response.ProjectSha256 != project.CurrentSha256 ||
            response.Results.Length != selected.Length || response.Results.Any(r => !MatchesSnapshot(r)))
            throw new InvalidOperationException("The batch reply did not match the selected saved revision.");
        pages = selected.Zip(response.Results, (query, report) => new Page(query, report)).ToArray();
        results.Items.Clear();
        results.Items.AddRange(pages.Select((page, index) => $"{index + 1}. {page.Query.TagName}  •  {page.Query.ProgramName ?? "Controller"}").ToArray());
        results.SelectedIndex = 0;
        status.Text = $"Traced {pages.Length} {((pages.Length == 1) ? "query" : "queries")}. Select a result to view its pages.";
    }

    private async Task MoveAsync(bool usage, bool first)
    {
        var index = results.SelectedIndex;
        if (index < 0 || index >= pages.Length) return;
        var page = pages[index];
        var offset = usage ? page.Report.NextOffset : page.Report.NextDependencyOffset;
        if (!first && offset is null) return;
        var query = page.Query with
        {
            Offset = first ? 0 : usage ? offset!.Value : page.Report.Offset,
            DependencyOffset = first ? 0 : usage ? page.Report.DependencyOffset : offset!.Value
        };
        var report = await client.PostAsync<LogicTraceReport>(Route, query);
        if (IsDisposed) return;
        if (!MatchesSnapshot(report) || report.Root != page.Report.Root || report.Offset != query.Offset ||
            report.DependencyOffset != query.DependencyOffset)
            throw new InvalidOperationException("The page reply did not match the saved trace.");
        pages[index] = page with { Report = report };
        DisplaySelected();
        status.Text = "Loaded the selected trace pages.";
    }

    private bool MatchesSnapshot(LogicTraceReport report) =>
        report.ProjectId == project.Id && report.ProjectSha256 == project.CurrentSha256;

    private LogicTraceReport? SelectedReport =>
        results.SelectedIndex >= 0 && results.SelectedIndex < pages.Length ? pages[results.SelectedIndex].Report : null;

    private LogicUsage? SelectedRung =>
        usages.CurrentRow?.DataBoundItem is LogicUsage { RungIndex: >= 0 } usage ? usage : null;

    private string? SelectedDependencyRung =>
        dependencies.CurrentRow?.DataBoundItem is LogicDependency { SourceXPath: var path } &&
        LadderPreview.RungRoutineXPath(path) is not null ? path : null;

    private async Task OpenRungAsync(LadderForm? ladder)
    {
        if (ladder is null) return;
        using (ladder)
        {
            var opened = await ladder.LoadInitialRungAsync();
            if (IsDisposed) return;
            ladder.ShowDialog(this);
            status.Text = $"Previewed saved rung {opened.Rungs[0].Number ?? (opened.Offset + 1).ToString(CultureInfo.InvariantCulture)}.";
        }
    }

    private void DisplaySelected()
    {
        var current = SelectedReport;
        usages.DataSource = current?.Usages;
        dependencies.DataSource = current?.Dependencies;
        diagnostics.Text = current is null ? "" : string.Join(Environment.NewLine, current.Diagnostics.Append("").Append(current.Boundary));
        summary.Text = current is null ? "Choose tags and run a trace." :
            $"{current.Root}   ·   Usages {Range(current.Offset, current.Usages.Length, current.TotalUsages)}" +
            $"   ·   Dependencies {Range(current.DependencyOffset, current.Dependencies.Length, current.TotalDependencies)}" +
            (current.Partial ? "   ·   Partial coverage" : "") + (current.Limited ? "   ·   Limited" : "");
        UpdateActions();
    }

    private void UpdateActions()
    {
        var current = SelectedReport;
        nextUsages.Enabled = !busy && current?.NextOffset is not null;
        nextDependencies.Enabled = !busy && current?.NextDependencyOffset is not null;
        reset.Enabled = !busy && current is not null && (current.Offset > 0 || current.DependencyOffset > 0);
        openRung.Enabled = !busy && SelectedRung is not null;
        openDependencyRung.Enabled = !busy && SelectedDependencyRung is not null;
    }

    private static string Range(int offset, int count, int total) => count == 0 ? $"0 shown / {total}" : $"{offset + 1}–{offset + count} / {total}";

    private async Task RunAsync(Func<Task> operation)
    {
        if (busy) return;
        busy = true;
        queries.Enabled = results.Enabled = run.Enabled = pageSize.Enabled = false;
        UpdateActions();
        status.Text = "Reading the selected saved revision…";
        try { await operation(); }
        catch (ServiceErrorException ex)
        {
            if (!IsDisposed)
                status.Text = ex.Error.Code == "stale_revision"
                    ? "The saved project changed. Close this window, refresh the project inventory, and reopen the trace."
                    : ex.Error.Message;
        }
        catch (Exception ex) { if (!IsDisposed) status.Text = ex.Message; }
        finally
        {
            busy = false;
            if (!IsDisposed)
            {
                queries.Enabled = results.Enabled = run.Enabled = pageSize.Enabled = true;
                UpdateActions();
            }
        }
    }

    internal async Task ExerciseWorkflowForTestAsync()
    {
        queries.Rows[0].SetValues("MotorCommand", "MainProgram", "both", "1", "all");
        queries.Rows[1].SetValues("RunPermissive", "MainProgram", "downstream", "1", "read");
        queries.Rows[2].SetValues("CountResult", "MainProgram", "both", "0", "write");
        queries.Rows[3].SetValues("CountResult", "MainProgram", "upstream", "1", "all");
        pageSize.Value = 1;
        await TraceBatchAsync();
        if (pages.Length != 4 || pages[0].Report.NextOffset is null || pages[0].Report.NextDependencyOffset is null)
            throw new InvalidOperationException("Expected four generated trace results and both page cursors.");
        await MoveAsync(usage: true, first: false);
        if (pages[0].Report.Offset != 1 || pages[0].Report.DependencyOffset != 0 || pages[1].Report.Offset != 0)
            throw new InvalidOperationException("Paging a usage changed another cursor.");
        await MoveAsync(usage: false, first: false);
        if (pages[0].Report.Offset != 1 || pages[0].Report.DependencyOffset != 1)
            throw new InvalidOperationException("Paging a dependency changed the usage cursor.");
        results.SelectedIndex = 1;
        if (pages[1].Report.Root != "Program:MainProgram.RunPermissive" || usages.Rows.Count != 1)
            throw new InvalidOperationException("The second trace did not populate its usage grid.");
        results.SelectedIndex = 2;
        usages.CurrentCell = usages.Rows[0].Cells[0];
        if (!openRung.Enabled || SelectedRung is not { Instruction: "ADD", RungIndex: 1 } selection)
            throw new InvalidOperationException("The arithmetic write must link to the second saved rung.");
        using (var ladder = new LadderForm(client, project, selection))
        {
            var opened = await ladder.LoadInitialRungAsync();
            if (opened.Rungs.Single().RawText != "XIC(MotorCommand)ADD(CountInput,1,CountResult);" ||
                opened.Rungs[0].Diagram is null)
                throw new InvalidOperationException("The trace must open the correct raw text and ladder diagram.");
        }
        using (var stale = new LadderForm(client, project with { CurrentSha256 = new string('0', 64) }, selection))
        {
            await RunAsync(async () => { await stale.LoadInitialRungAsync(); });
            if (!status.Text.Contains("The saved project changed.", StringComparison.Ordinal) || SelectedRung != selection)
                throw new InvalidOperationException("A stale ladder request must be refused and retain the selected usage.");
        }
        results.SelectedIndex = 3;
        dependencies.CurrentCell = dependencies.Rows[0].Cells[0];
        if (!openDependencyRung.Enabled || SelectedDependencyRung is not { } dependencyPath)
            throw new InvalidOperationException("The arithmetic dependency must link to its saved rung.");
        using (var ladder = new LadderForm(client, project, dependencyPath))
        {
            var opened = await ladder.LoadInitialRungAsync();
            if (opened.Offset != 1 || opened.Rungs.Single().RawText != "XIC(MotorCommand)ADD(CountInput,1,CountResult);")
                throw new InvalidOperationException("The selected dependency did not open the same saved rung as the write usage.");
        }
        results.SelectedIndex = 0;
        await MoveAsync(usage: false, first: true);
        if (pages[0].Report.Offset != 0 || pages[0].Report.DependencyOffset != 0)
            throw new InvalidOperationException("First pages did not reset both cursors.");
        var retained = pages;
        queries.Rows[1].Cells[0].Value = "MissingTag";
        await RunAsync(TraceBatchAsync);
        if (!ReferenceEquals(retained, pages) || !status.Text.Contains("Trace query 2:", StringComparison.Ordinal))
            throw new InvalidOperationException("An invalid row should identify its query and retain the preceding result.");
        queries.Rows[1].Cells[0].Value = "RunPermissive";
        await TraceBatchAsync();
    }
}
