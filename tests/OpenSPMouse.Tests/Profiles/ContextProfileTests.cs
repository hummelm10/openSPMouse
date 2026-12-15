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
    public void FusionBridgeIgnoresUntrustedContextMessages(string line)
    {
        Assert.False(FusionBridge.TryReadContext(line, out _));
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
                Assert.Equal(320 * 240 * 2, design.Rgb565.Length);
                Assert.Equal(320 * 240 * 2, sketch.Rgb565.Length);
                Assert.False(design.Rgb565.SequenceEqual(sketch.Rgb565));
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "LCD rendering stalled");
        if (failure is not null) throw failure;
    }
}
