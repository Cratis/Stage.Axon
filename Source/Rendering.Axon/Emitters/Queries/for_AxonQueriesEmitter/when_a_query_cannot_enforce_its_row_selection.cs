// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Rendering.Axon.Emitters.Projections.for_AxonProjectionsEmitter.given;
using Cratis.Stage.Rendering.Axon.Sdk;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Emitters.Queries.for_AxonQueriesEmitter;

public class when_a_query_cannot_enforce_its_row_selection : a_view_request
{
    [Theory]
    [InlineData("fixed predicate", "FindTotal")]
    [InlineData("caller-sourced argument", "FindTotal")]
    [InlineData("caller-sourced key part", "FindMetric")]
    void should_deny_http_and_axon_access(string selection, string name)
    {
        var application = _request.Model.Application;
        application = application with
        {
            Modules = [.. application.Modules.Select(module => module with
            {
                Features = [.. module.Features.Select(feature => feature with
                {
                    Slices = [.. feature.Slices.Select(slice => slice with
                    {
                        Queries = [.. slice.Queries.Select(query => query.Name == name ? SelectRows(query, selection) : query)]
                    })]
                })]
            })]
        };
        var model = selection == "fixed predicate"
            ? ExecutableSemanticModel.Create(_request.Model.LanguageVersion, _request.Model.SemanticVersion, application)
            : ExecutableSemanticModel.Create(LanguageVersion.V83, SemanticVersion.V83, application);
        var context = new AxonEmissionContext(_request with { Model = model }, new(_request.Profile));
        new AxonQueriesEmitter().Emit(context);

        Code("Endpoint").ShouldContain("@PreAuthorize(\"denyAll()\")");
        Code("Handler").ShouldContain("throw new AccessDeniedException");
        context.Degradation.UnsupportedConstructs.Select(diagnostic => diagnostic.Code).ShouldContain("STAGE-AXON-AUTHORIZATION");

        string Code(string suffix) => Text(context.Artifacts.Single(artifact => artifact.RelativePath.EndsWith($"/{name}{suffix}.java", StringComparison.Ordinal)));
    }

    [Fact]
    void should_deny_a_performed_query_over_a_per_stream_view()
    {
        // ESM forbids declarative queries on per-stream views. A performed query reaches the renderer through its implementation requirement.
        var slice = ScopeSelection.Select(_request).Single(located => located.Slice.Name == "Totals").Slice;
        var query = slice.PerformedQueries.Single();
        var keyType = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.Text);
        var stream = new SemanticEventStream(SemanticId.Create(SemanticKind.EventStream, "History"), "History", "stream") { StreamIdType = keyType };
        var source = new SemanticEventSource(SemanticId.Create(SemanticKind.EventSource, "Totals"), "Totals", "aggregate", [stream]) { IdentifierType = keyType };
        var application = UpdateSlice(slice.Id, current => current with
        {
            Queries = [],
            ReadModels = [current.ReadModels.Single() with { Stream = new(source.Id, stream.Id) }]
        }) with { EventSources = [source], CommandReadMode = SemanticCommandReadMode.Protected };
        var model = ExecutableSemanticModel.Create(_request.Model.LanguageVersion, _request.Model.SemanticVersion, application);
        var context = new AxonEmissionContext(_request with { Model = model }, new(_request.Profile));
        new AxonQueriesEmitter().Emit(context);

        Code("Endpoint").ShouldContain("@PreAuthorize(\"denyAll()\")");
        Code("Handler").ShouldContain("throw new AccessDeniedException");
        context.Degradation.UnsupportedConstructs.Where(diagnostic => diagnostic.Artifact == query.Id).Select(diagnostic => diagnostic.Code).ShouldContain("STAGE-AXON-AUTHORIZATION");

        string Code(string suffix) => Text(context.Artifacts.Single(artifact => artifact.RelativePath.EndsWith($"/{query.Name}{suffix}.java", StringComparison.Ordinal)));
    }

    static SemanticKeyedQuery SelectRows(SemanticKeyedQuery query, string selection) => selection switch
    {
        "fixed predicate" => query with
        {
            Cardinality = SemanticQueryCardinality.Many,
            Argument = null,
            KeyProperty = null,
            Where = new SemanticComparison(new(query.KeyProperty!.Value, null), SemanticComparisonOperator.Equal, new(default, new SemanticTextValue("global")))
        },
        "caller-sourced argument" => query with { Argument = query.Argument! with { Source = SemanticQueryArgumentSource.IdentityUserName } },
        _ => query with { KeyParts = query.KeyParts.SetItem(0, query.KeyParts[0] with { Source = SemanticQueryArgumentSource.IdentityUserName }) }
    };
}
