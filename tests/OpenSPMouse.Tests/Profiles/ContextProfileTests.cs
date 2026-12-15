using System.Text.Json;
using OpenSPMouse.App;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class ContextProfileTests
{
    [Fact]
    public void ContextOverridesOnlyItsOwnKeysAndInheritsOtherMappings()
    {
        var document = new ProfileDocument();
        var fusion = new ProfileDefinition { Name = "Fusion", Executable = "Fusion360.exe" };
        fusion.GetOrCreateButton(13).ShortLabel = "Design command";
        var sketch = new ProfileContextDefinition { Id = "fusion.sketch", Name = "Sketch" };
        sketch.GetOrCreateButton(13).ShortLabel = "Line";
        fusion.Contexts.Add(sketch);
        document.Profiles.Add(fusion);

        Assert.Equal("Line", document.ResolveButton(fusion, 13, "fusion.sketch")?.ShortLabel);
        Assert.Equal("Design command", document.ResolveButton(fusion, 13, "fusion.design")?.ShortLabel);
        Assert.Equal("Fit", document.ResolveButton(fusion, 2, "fusion.sketch")?.ShortLabel);
    }

    [Fact]
    public void ContextValidationRejectsDuplicateIdentifiersAndButtonNumbers()
    {
        var document = new ProfileDocument();
        var fusion = new ProfileDefinition { Name = "Fusion", Executable = "Fusion360.exe" };
        fusion.Contexts.Add(new ProfileContextDefinition { Id = "fusion.sketch", Name = "Sketch" });
        fusion.Contexts.Add(new ProfileContextDefinition { Id = "FUSION.SKETCH", Name = "Duplicate" });
        document.Profiles.Add(fusion);
        Assert.Throws<InvalidDataException>(document.Validate);

        fusion.Contexts.RemoveAt(1);
        fusion.Contexts[0].Buttons.Add(new ButtonBinding { Key = 13 });
        fusion.Contexts[0].Buttons.Add(new ButtonBinding { Key = 13 });
        Assert.Throws<InvalidDataException>(document.Validate);
    }

    [Theory]
    [InlineData("{\"t\":\"context\",\"value\":\"fusion.sketch\"}", "fusion.sketch")]
    [InlineData("{\"t\":\"context\",\"value\":\"fusion.design\"}", "fusion.design")]
    [InlineData("{\"t\":\"context\",\"value\":\"fusion.tab.solidtab\"}", "fusion.tab.solidtab")]
    [InlineData("{\"t\":\"context\",\"value\":\"fusion.tab.mesh_2\"}", "fusion.tab.mesh_2")]
    public void FusionBridgeReadsKnownContextMessages(string line, string expected)
    {
        Assert.True(FusionBridge.TryReadContext(line, out var context));
        Assert.Equal(expected, context);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("not-json")]
    [InlineData("{\"t\":\"context\",\"value\":\"other.app\"}")]
    [InlineData("{\"t\":\"context\",\"value\":99}")]
    [InlineData("{\"t\":\"context\",\"value\":\"fusion.tab.\"}")]
    [InlineData("{\"t\":\"context\",\"value\":\"fusion.tab.SolidTab\"}")]
    [InlineData("{\"t\":\"context\",\"value\":\"fusion.tab.solid/tab\"}")]
    public void FusionBridgeIgnoresUntrustedContextMessages(string line)
    {
        Assert.False(FusionBridge.TryReadContext(line, out _));
    }

    [Theory]
    [InlineData("tool:create-sketch", "tool", "create-sketch")]
    [InlineData(" TOOL:Revolve ", "tool", "revolve")]
    [InlineData("view:top", "view", "top")]
    [InlineData("view:roll90", "view", "roll90")]
    [InlineData("view:roll90-ccw", "view", "roll90-ccw")]
    [InlineData("fit", "view", "fit")]
    public void FusionBridgeBuildsBoundedSymbolicCommands(string command, string kind, string name)
    {
        Assert.True(FusionBridge.TryBuildCommandMessage(command, out var message));
        using var json = JsonDocument.Parse(message);
        Assert.Equal(kind, json.RootElement.GetProperty("t").GetString());
        Assert.Equal(name, json.RootElement.GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("tool:")]
    [InlineData("tool:../revolve")]
    [InlineData("tool:create_sketch")]
    [InlineData("tool:éxtrude")]
    [InlineData("tool:one two")]
    [InlineData("external-command")]
    public void FusionBridgeRejectsUnsafeOrUnknownCommands(string command)
    {
        Assert.False(FusionBridge.TryBuildCommandMessage(command, out _));
    }

    [Fact]
    public void FusionBridgeRejectsOversizedContextAndToolName()
    {
        var longName = new string('a', 65);
        Assert.False(FusionBridge.TryBuildCommandMessage("tool:" + longName, out _));
        Assert.False(FusionBridge.TryReadContext(
            "{\"t\":\"context\",\"value\":\"fusion.tab." + longName + "\"}", out _));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("{\"t\":42,\"app\":\"openspmouse-fusion\"}")]
    [InlineData("{\"t\":\"hello\",\"app\":42}")]
    [InlineData("{\"t\":\"hello\",\"app\":\"other\"}")]
    [InlineData("not-json")]
    public void FusionBridgeRejectsMalformedHelloWithoutThrowing(string line)
    {
        Assert.False(FusionBridge.IsFusionHello(line));
    }

    [Fact]
    public void FusionBridgeAcceptsItsOwnHello()
    {
        Assert.True(FusionBridge.IsFusionHello("{\"t\":\"hello\",\"app\":\"openspmouse-fusion\"}"));
    }

    [Fact]
    public void BundledIconNamesStayInsideInstalledAssetFolder()
    {
        var resolved = LcdPreviewRenderer.ResolveIconPath("builtin:fusion-sketch-line");
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "Assets", "ButtonIcons", "fusion-sketch-line.png"),
            resolved);
        Assert.Null(LcdPreviewRenderer.ResolveIconPath("builtin:../vendor-logo"));
    }

    [Fact]
    public void FusionDesignAndSketchProduceDistinctFullSizeLcdFrames()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var document = new ProfileDocument();
                var fusion = document.ForExecutable("Fusion360.exe");
                var design = LcdPreviewRenderer.Render(fusion, document.GlobalProfile, 100, "fusion.design");
                var sketch = LcdPreviewRenderer.Render(fusion, document.GlobalProfile, 100, "fusion.sketch");
                var unknownTab = LcdPreviewRenderer.Render(fusion, document.GlobalProfile, 100,
                    "fusion.tab.futuretab");
                var solid = fusion.Contexts.Single(context => context.Id == "fusion.tab.solidtab");
                solid.GetOrCreateButton(13).ShortLabel = "Custom Solid Tool";
                var solidFrame = LcdPreviewRenderer.Render(fusion, document.GlobalProfile, 100,
                    "fusion.tab.solidtab");
                Assert.Equal(320 * 240 * 2, design.Rgb565.Length);
                Assert.Equal(320 * 240 * 2, sketch.Rgb565.Length);
                Assert.False(design.Rgb565.SequenceEqual(sketch.Rgb565));
                Assert.True(design.Rgb565.SequenceEqual(unknownTab.Rgb565));
                Assert.False(design.Rgb565.SequenceEqual(solidFrame.Rgb565));
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "LCD rendering stalled");
        if (failure is not null) throw failure;
    }
}
