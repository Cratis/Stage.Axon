// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Emitters.Projections.for_AxonProjectionsEmitter;

public class when_a_projection_may_only_update_existing_rows : given.a_view_request
{
    [Fact]
    void should_not_register_a_projector_that_can_create_rows()
    {
        var application = _request.Model.Application;
        var slice = application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices).Single(candidate => candidate.Name == "ContextTotals");
        var projection = slice.Projections.Single();
        var transition = projection.Scope!.From.Single();
        var property = slice.Events.Single(@event => @event.Id == transition.EventContract).Properties.Single();
        var updateOnly = transition with { UpdateOnly = true, Key = new SemanticProjectionValueKey(new SemanticProjectionEventProperty([property.Id])) };
        var updated = slice with { Projections = [projection with { Scope = projection.Scope with { From = [updateOnly] } }] };
        application = application with
        {
            Modules = [.. application.Modules.Select(module => module with
            {
                Features = [.. module.Features.Select(feature => feature with { Slices = [.. feature.Slices.Select(candidate => candidate.Id == slice.Id ? updated : candidate)] })]
            })]
        };
        var model = ExecutableSemanticModel.Create(LanguageVersion.V82, SemanticVersion.V82, application);
        var context = new AxonEmissionContext(_request with { Model = model }, new(_request.Profile));
        new AxonProjectionsEmitter().Emit(context);

        var projector = context.Artifacts.Single(artifact => artifact.Sources.Contains(projection.Id) && artifact.RelativePath.EndsWith("Projector.java", StringComparison.Ordinal));
        Text(projector).ShouldNotContain("@EventHandler");
        context.Degradation.UnsupportedConstructs.Single(diagnostic => diagnostic.Artifact == projection.Id).Code.ShouldEqual("STAGE-AXON-0310");
    }
}
