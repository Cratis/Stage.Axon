// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Specifications;
using Cratis.Stage.Contracts.Rendering;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.for_AxonArtifactRenderPlanner;

public class when_selecting_a_file_header : given.an_axon_request
{
    const string LegacyInputName = "axon-render:file-header";

    [Fact]
    void should_emit_no_header_by_default()
    {
        var plan = AxonRendering.PlanFrom(loaded, request.Scope);
        plan.Success.ShouldBeTrue();
        plan.Artifacts.Any(IsJava).ShouldBeTrue();
        plan.Artifacts.Where(IsJava).All(artifact => Text(artifact).StartsWith("package ", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    void should_treat_an_empty_header_as_absent() =>
        AxonRendering.CreateProfile(fileHeader: []).Inputs.Select(input => input.Name).SequenceEqual(request.Profile.Inputs.Select(input => input.Name)).ShouldBeTrue();

    [Theory]
    [InlineData(new[] { "Copyright (c) Example" }, "// Copyright (c) Example\n\n")]
    [InlineData(new[] { "Copyright (c) Example", "All rights reserved." }, "// Copyright (c) Example\n// All rights reserved.\n\n")]
    [InlineData(new[] { "Example  ", "", "*/ public class NotCode {}" }, "// Example\n//\n// */ public class NotCode {}\n\n")]
    public void should_prefix_only_java_files_once(string[] lines, string header)
    {
        var baseline = AxonRendering.PlanFrom(loaded, request.Scope);
        var profile = AxonRendering.CreateProfile(fileHeader: [.. lines]);
        var plan = AxonRendering.PlanFrom(loaded, request.Scope, profile: profile);
        plan.Success.ShouldBeTrue();
        plan.Artifacts.Length.ShouldEqual(baseline.Artifacts.Length);
        profile.Inputs.Any(input => input.Name == ArtifactFileHeader.InputName).ShouldBeTrue();
        foreach (var artifact in plan.Artifacts)
        {
            var original = baseline.Artifacts.Single(item => item.RelativePath == artifact.RelativePath);
            Text(artifact).ShouldEqual((IsJava(artifact) ? header : string.Empty) + Text(original));
            artifact.Sources.SequenceEqual(original.Sources).ShouldBeTrue();
        }
        plan.Artifacts.Any(artifact => artifact.RelativePath.Contains("/runtime/", StringComparison.Ordinal)).ShouldBeTrue();
        plan.Artifacts.Any(artifact => artifact.RelativePath.StartsWith("src/test/java/", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("two\nlines")]
    [InlineData("two\rlines")]
    [InlineData(null)]
    public void should_reject_header_lines_that_are_not_single_line_text(string? line) =>
        Assert.Throws<InvalidArtifactRenderContract>(() => AxonRendering.CreateProfile(fileHeader: [line!]));

    [Theory]
    [InlineData("two\\u000alines")]
    [InlineData("two\\uuuu000Dlines")]
    public void should_refuse_java_unicode_escapes_with_stage_header_002(string line)
    {
        var profile = AxonRendering.CreateProfile(fileHeader: [line]);
        var plan = AxonRendering.PlanFrom(loaded, request.Scope, profile: profile);
        plan.Success.ShouldBeFalse();
        plan.Artifacts.ShouldBeEmpty();
        plan.Diagnostics.Any(diagnostic => diagnostic.Code == "STAGE-HEADER-002").ShouldBeTrue();
    }

    [Theory]
    [InlineData(ArtifactFileHeader.InputName, "1", "not json")]
    [InlineData(ArtifactFileHeader.InputName, "1", "null")]
    [InlineData(ArtifactFileHeader.InputName, "1", "[]")]
    [InlineData(ArtifactFileHeader.InputName, "1", "[null]")]
    [InlineData(ArtifactFileHeader.InputName, "1", "[\"two\\nlines\"]")]
    [InlineData(ArtifactFileHeader.InputName, "1", "[\"two\\rlines\"]")]
    [InlineData(ArtifactFileHeader.InputName, "1", "[ \"noncanonical\" ]")]
    [InlineData(ArtifactFileHeader.InputName, "2", "[\"Example\"]")]
    [InlineData(LegacyInputName, "1", "not json")]
    [InlineData(LegacyInputName, "1", "null")]
    [InlineData(LegacyInputName, "1", "[]")]
    [InlineData(LegacyInputName, "1", "[null]")]
    [InlineData(LegacyInputName, "1", "[\"two\\nlines\"]")]
    [InlineData(LegacyInputName, "1", "[\"two\\rlines\"]")]
    [InlineData(LegacyInputName, "1", "[ \"noncanonical\" ]")]
    [InlineData(LegacyInputName, "2", "[\"Example\"]")]
    public void should_refuse_malformed_header_inputs_with_stage_header_001(string name, string version, string json)
    {
        var input = ArtifactRenderInput.Create(name, version, [.. Encoding.UTF8.GetBytes(json)]);
        var plan = PlanWithInputs(input);
        plan.Success.ShouldBeFalse();
        plan.Artifacts.ShouldBeEmpty();
        plan.Diagnostics.Any(diagnostic => diagnostic.Code == "STAGE-HEADER-001").ShouldBeTrue();
    }

    [Fact]
    void should_refuse_a_duplicated_header_input_with_stage_header_001()
    {
        var canonical = ArtifactFileHeader.CreateInput(["Example"]);
        var legacy = ArtifactRenderInput.Create(LegacyInputName, "1", canonical.Bytes);
        var plan = PlanWithInputs(canonical, legacy);
        plan.Success.ShouldBeFalse();
        plan.Artifacts.ShouldBeEmpty();
        plan.Diagnostics.Any(diagnostic => diagnostic.Code == "STAGE-HEADER-001").ShouldBeTrue();
    }

    [Fact]
    void should_admit_the_legacy_alias()
    {
        var legacy = ArtifactRenderInput.Create(LegacyInputName, "1", ArtifactFileHeader.CreateInput(["Example"]).Bytes);
        var plan = PlanWithInputs(legacy);
        plan.Success.ShouldBeTrue();
        plan.Artifacts.Any(IsJava).ShouldBeTrue();
        plan.Artifacts.Where(IsJava).All(artifact => Text(artifact).StartsWith("// Example\n\n", StringComparison.Ordinal)).ShouldBeTrue();
    }

    ArtifactRenderPlan PlanWithInputs(params ArtifactRenderInput[] inputs)
    {
        var profile = ArtifactRenderProfile.Create(request.Profile.Target, request.Profile.TargetVersion, request.Profile.Renderer, request.Profile.RendererVersion, request.Profile.Inputs.AddRange(inputs));
        return AxonRendering.PlanFrom(loaded, request.Scope, profile: profile);
    }

    static bool IsJava(PlannedArtifact artifact) => artifact.RelativePath.EndsWith(".java", StringComparison.Ordinal);

    static string Text(PlannedArtifact artifact) => Encoding.UTF8.GetString(artifact.Bytes.AsSpan());
}
