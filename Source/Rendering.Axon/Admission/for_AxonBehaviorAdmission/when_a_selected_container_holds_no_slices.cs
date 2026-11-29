// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Rendering.Axon.Sdk;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Admission.for_AxonBehaviorAdmission;

public class when_a_selected_container_holds_no_slices : given.a_model_with_behaviors
{
    [Theory]
    [InlineData(ArtifactRenderScopeKind.Module)]
    [InlineData(ArtifactRenderScopeKind.Feature)]
    [InlineData(ArtifactRenderScopeKind.Application)]
    void should_report_code_backed_providers_and_their_implementations_and_refuse_in_strict_mode(ArtifactRenderScopeKind kind)
    {
        var provided = new SemanticProvidedValue("Tenant", new SemanticCodeProvideSource("Resolve")) { Type = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.WholeNumber) };
        var located = ScopeSelection.Select(request).First(item => !item.Slice.Commands.IsDefaultOrEmpty);
        var emptyFeature = located.Features[0] with { Id = SemanticId.Create(SemanticKind.Feature, "Hollow.Empty"), Name = "Empty", Features = [], Slices = [], Provides = [provided] };
        var module = located.Module with { Id = SemanticId.Create(SemanticKind.Module, "Hollow"), Name = "Hollow", Provides = [], Features = [emptyFeature] };
        var application = request.Model.Application with { Modules = [.. request.Model.Application.Modules, module] };
        languageVersion = LanguageVersion.V57;
        semanticVersion = SemanticVersion.V57;
        Replace(application);

        var address = SemanticAddress.ForSlice(ApplicationIdentity.Create(application.Name), module.Name, [emptyFeature.Name], "Unused");
        var requirement = new SemanticImplementationRequirement(SemanticImplementationRole.ProvideValue, address, null, "java", null, "hash", new(emptyFeature.Id, default, default)) { RequirementId = "tenant", RequiredCapability = "provider-defined" };
        var artifact = kind switch
        {
            ArtifactRenderScopeKind.Module => module.Id,
            ArtifactRenderScopeKind.Feature => emptyFeature.Id,
            _ => application.Id
        };
        request = request with { Scope = new(kind, artifact), AdditionalScopes = [], ImplementationRequirements = [requirement] };

        if (kind != ArtifactRenderScopeKind.Application) ScopeSelection.Select(request).ShouldBeEmpty();
        var decisions = AxonBehaviorAdmission.Classify(request).Where(decision => decision.Owner == emptyFeature.Id).ToArray();

        decisions.Where(decision => decision.Code == AxonRefusalCodes.UnsupportedSemantics).Select(decision => decision.ModelPath)
            .ShouldContainOnly($"{emptyFeature.Id}/unsupported/provides");
        decisions.Count(decision => decision.Code == AxonRefusalCodes.Implementation).ShouldEqual(1);

        context = new(request, new(AxonRendering.CreateProfile(strict: true)));
        AxonBehaviorAdmission.Apply(context, decisions);
        context.Degradation.Refusals.SelectMany(refusal => refusal.Codes).Distinct().Order().ShouldContainOnly([AxonRefusalCodes.Implementation, AxonRefusalCodes.UnsupportedSemantics]);
    }
}
