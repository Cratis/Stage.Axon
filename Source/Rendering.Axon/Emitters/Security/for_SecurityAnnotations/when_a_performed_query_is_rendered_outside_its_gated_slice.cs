// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Contracts.Rendering;
using Cratis.Stage.Rendering.Axon.Emitters.Queries;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Emitters.Security.for_SecurityAnnotations;

public class when_a_performed_query_is_rendered_outside_its_gated_slice : Specification
{
    [Fact]
    async Task should_deny_access_from_the_ungated_read_model_slice()
    {
        var request = await given.availability_models.Request("inline-java-policy-performers", "slice", "Register");
        var application = request.Model.Application;
        var module = application.Modules.Single();
        var feature = module.Features.Single();
        var target = feature.Slices.Single(slice => slice.Name == "Active");
        var declaring = feature.Slices.Single(slice => slice.Name == "Register") with { PerformedQueries = target.PerformedQueries };
        feature = feature with { Slices = [declaring, target with { PerformedQueries = [] }] };
        application = application with { Modules = [module with { Features = [feature] }] };
        var model = ExecutableSemanticModel.Create(request.Model.LanguageVersion, request.Model.SemanticVersion, application);
        var scoped = request with { Model = model, Scope = new(ArtifactRenderScopeKind.Slice, target.Id) };
        var context = new AxonEmissionContext(scoped, new(scoped.Profile));
        new AxonQueriesEmitter().Emit(context);

        var query = declaring.PerformedQueries.Single(query => query.Name == "PerformedAccounts");
        Code(query.Name + "Endpoint").ShouldContain("@PreAuthorize(\"denyAll()\")");
        Code(query.Name + "Handler").ShouldContain("@Secured({})");
        context.Degradation.UnsupportedConstructs.Where(diagnostic => diagnostic.Artifact == query.Id).Select(diagnostic => diagnostic.Code).ShouldContain("STAGE-AXON-AUTHORIZATION");

        string Code(string type) => Encoding.UTF8.GetString(context.Artifacts.Single(artifact => artifact.RelativePath.EndsWith($"/{type}.java", StringComparison.Ordinal)).Bytes.AsSpan());
    }
}
