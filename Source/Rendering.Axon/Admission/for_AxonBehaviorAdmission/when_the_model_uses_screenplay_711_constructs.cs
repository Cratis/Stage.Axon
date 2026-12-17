// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Rendering.Axon.Sdk;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Admission.for_AxonBehaviorAdmission;

public class when_the_model_uses_screenplay_711_constructs : given.a_model_with_behaviors
{
    [Theory]
    [InlineData("query tones")]
    [InlineData("authored decision-read refusal message")]
    void should_warn_by_default_and_refuse_in_strict_mode(string construct)
    {
        var located = ScopeSelection.Select(request).First(item => construct == "query tones" ? !item.Slice.Queries.IsDefaultOrEmpty : !item.Slice.Commands.IsDefaultOrEmpty);
        var slice = located.Slice;
        var outcome = new SemanticQueryToneOutcome("positive", "Open");
        slice = construct switch
        {
            "query tones" => slice with { Queries = [slice.Queries[0] with { Tones = new SemanticQueryTone("status", [], outcome) }] },
            _ => slice with { Commands = [slice.Commands[0] with { Reads = [new SemanticDecisionRead("account", default, default, SemanticDecisionReadPresence.Required) { Message = "No such account." }] }] }
        };
        var decisions = AxonUnsupportedSemantics.Decisions(request.Model.Application, [located with { Slice = slice }], "example").Where(decision => decision.Intent.Contains(construct, StringComparison.Ordinal)).ToArray();
        decisions.ShouldNotBeEmpty();
        context = new(request, new(AxonRendering.CreateProfile()));
        AxonBehaviorAdmission.Apply(context, decisions);
        context.Degradation.UnsupportedConstructs.All(diagnostic => diagnostic.Severity == ArtifactRenderDiagnosticSeverity.Warning).ShouldBeTrue();
        context = new(request, new(AxonRendering.CreateProfile(strict: true)));
        AxonBehaviorAdmission.Apply(context, decisions);
        context.Degradation.Refusals.SelectMany(refusal => refusal.Codes).Distinct().ShouldContainOnly("STAGE-AXON-UNSUPPORTED-SEMANTICS");
    }
}
