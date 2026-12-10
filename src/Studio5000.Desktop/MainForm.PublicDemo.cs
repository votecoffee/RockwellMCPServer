using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using Studio5000.Core;

namespace Studio5000.Desktop;

public sealed partial class MainForm
{
    // A reproducible media export of real controls and real HTTP operations.
    // The isolated root opt-in prevents accidental use of a normal installation.
    internal async Task RenderPublicDemoAsync(string root, string outputDirectory)
    {
        if (!File.Exists(Path.Combine(root, ".local", "generated-offline-demo.txt")))
            throw new InvalidOperationException("Public demo requires an explicitly isolated generated-fixture workspace.");
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "service.local.json")));
        var options = settings.RootElement.GetProperty("Studio5000");
        if (options.GetProperty("EnableControllerOperations").GetBoolean() ||
            options.GetProperty("AutoStartSdkService").GetBoolean() ||
            options.GetProperty("NativeBridgePath").ValueKind != JsonValueKind.Null ||
            options.GetProperty("CipBridgePath").ValueKind != JsonValueKind.Null)
            throw new InvalidOperationException("Public demo requires native, controller and CIP operations disabled.");
        var output = Path.GetFullPath(outputDirectory);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new InvalidOperationException("Choose a new empty demo output folder.");
        Directory.CreateDirectory(output);
        var sourcePath = Path.Combine(root, "examples", "ConveyorDemo.L5X");
        var original = File.ReadAllBytes(sourcePath);
        var document = XDocument.Load(sourcePath);
        if (document.Descendants("Controller").Single().Attribute("Name")?.Value != "ConveyorDemo")
            throw new InvalidOperationException("Only the maintained generated conveyor fixture is supported.");
        static string Hash(byte[] value) => Convert.ToHexString(SHA256.HashData(value)).ToLowerInvariant();
        static void Frame(Form view, string path)
        {
            view.PerformLayout(); view.Refresh(); Application.DoEvents();
            using var bitmap = new Bitmap(view.Width, view.Height);
            view.DrawToBitmap(bitmap, new Rectangle(Point.Empty, view.Size)); bitmap.Save(path, ImageFormat.Png);
        }
        Size = new(1440, 960); StartPosition = FormStartPosition.Manual;
        Location = new(-30000, -30000); ShowInTaskbar = false; Show();
        project = await client.PostAsync<ProjectInfo>("/api/projects", new RegisterRequest(sourcePath));
        await RefreshAsync(project.Id);
        status.Text = "1 / 5  ·  Open generated ConveyorDemo.L5X  ·  Original file preserved";
        Frame(this, Path.Combine(output, "01-open.png"));
        using (var ladder = new LadderForm(client, project))
        {
            ladder.Size = Size; ladder.StartPosition = FormStartPosition.Manual;
            ladder.Location = Location; ladder.ShowInTaskbar = false;
            await ladder.LoadForPublicDemoAsync(); ladder.Show();
            Frame(ladder, Path.Combine(output, "02-ladder.png")); ladder.Close();
        }
        var current = project ?? throw new InvalidOperationException("Demo project missing.");
        var inspection = await client.GetAsync<Inspection>($"/api/projects/{current.Id}/elements?kind=Routine");
        xpath.Text = inspection.Elements.First().XPath + "/RLLContent/Rung[@Number='0']/Comment";
        operation.SelectedItem = "set_text"; attribute.Clear();
        editor.Text = "Reviewed offline: run permissive, mode selection and fault interlock gate the motor command.";
        tabs.SelectedIndex = 0;
        status.Text = "3 / 5  ·  Edit one rung comment  ·  Logic and tag values remain unchanged";
        Frame(this, Path.Combine(output, "03-edit.png"));
        await PreviewAsync();
        Frame(this, Path.Combine(output, "04-review.png"));
        await ApplyAsync();
        current = project ?? throw new InvalidOperationException("Applied demo project missing.");
        var artifact = await client.PostAsync<Artifact>($"/api/projects/{current.Id}/exports", new ExportRequest(current.CurrentSha256));
        var exportPath = Path.Combine(root, "artifacts", "exports", "public-demo", current.Id, "ConveyorDemo-reviewed.L5X");
        Directory.CreateDirectory(Path.GetDirectoryName(exportPath)!);
        var saved = await client.PostAsync<SavedArtifact>($"/api/artifacts/{artifact.Id}/save", new SaveArtifactRequest(exportPath));
        var exported = File.ReadAllBytes(saved.Path);
        var after = XDocument.Load(saved.Path);
        if (Hash(File.ReadAllBytes(sourcePath)) != Hash(original) || Hash(exported) != saved.Sha256 || current.Revision != 1)
            throw new InvalidOperationException("Public demo preservation/readback failed.");
        document.Descendants("Comment").Remove(); after.Descendants("Comment").Remove();
        if (!XNode.DeepEquals(document, after)) throw new InvalidOperationException("Unexpected non-comment change in demo export.");
        review.Text = "OFFLINE PIPELINE COMPLETE\r\n\r\n" +
            "Opened generated L5X → inspected ladder → reviewed comment → applied revision → saved new export\r\n\r\n" +
            $"Revision: 0 → {current.Revision}\r\nExport: ConveyorDemo-reviewed.L5X\r\nSHA-256: {saved.Sha256}\r\n\r\n" +
            "Verified: original input preserved; logic, tags and configuration unchanged.\r\nNo controller connection or vendor SDK job.";
        tabs.SelectedIndex = 1; status.Text = "5 / 5  ·  New L5X exported and hash-verified  ·  Original source unchanged";
        Frame(this, Path.Combine(output, "05-export.png"));
        File.WriteAllText(Path.Combine(output, "verification.json"), JsonSerializer.Serialize(new
        {
            sourceSha256 = Hash(original), resultSha256 = saved.Sha256, revision = current.Revision,
            originalPreserved = true, nonCommentContentPreserved = true,
            controllerConnectionAttempted = false, nativeBridgeExecuted = false,
            rendering = "Real WinForms controls rendered during an isolated HTTP workflow; not a screen recording"
        }, ProjectService.Json));
        Close();
    }
}
