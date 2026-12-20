// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Rendering.Axon.Emitters;

using Cratis.Stage.Rendering.Axon.Emitters.Projections.for_AxonProjectionsEmitter.given;
using Cratis.Stage.Rendering.Axon.Emitters.Queries;
using Cratis.Stage.Rendering.Axon.Sdk;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Specifications.Views.for_AxonViewLiveSpecs;

public class when_live_views_are_not_renderable : a_view_request
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_not_generate_a_passing_subscription_spec_for_an_unsupported_view(bool updateOnly)
    {
        var slice = ScopeSelection.Select(_request).Single(located => located.Slice.Name == "ContextTotals").Slice;
        var query = slice.Queries.Single() with { Delivery = SemanticQueryDelivery.Live };
        var supported = slice with { Queries = [query] };
        var unsupported = updateOnly ? RequireExistingRows(supported) : WithFixedPredicate(supported, query);

        GeneratesSubscriptionSpec(supported, _request.Model.LanguageVersion, _request.Model.SemanticVersion).ShouldBeTrue();
        GeneratesSubscriptionSpec(unsupported, updateOnly ? LanguageVersion.V82 : _request.Model.LanguageVersion, updateOnly ? SemanticVersion.V82 : _request.Model.SemanticVersion).ShouldBeFalse();

        bool GeneratesSubscriptionSpec(SemanticSlice candidate, LanguageVersion language, SemanticVersion semantic)
        {
            var model = ExecutableSemanticModel.Create(language, semantic, UpdateSlice(slice.Id, _ => candidate));
            var context = new AxonEmissionContext(_request with { Model = model }, new(_request.Profile));
            new AxonQueriesEmitter().Emit(context);
            return context.Artifacts.Exists(artifact => artifact.Sources.Contains(query.Id) && artifact.RelativePath.EndsWith("SubscriptionTest.java", StringComparison.Ordinal));
        }
    }

    static SemanticSlice WithFixedPredicate(SemanticSlice slice, SemanticKeyedQuery query)
    {
        var property = slice.ReadModels.Single().Properties.Single(candidate => candidate.Name == "name");
        var where = new SemanticComparison(new(property.Id, null), SemanticComparisonOperator.Equal, new(default, SemanticValue.Text("global")));
        return slice with { Queries = [query with { Where = where }] };
    }

    static SemanticSlice RequireExistingRows(SemanticSlice slice)
    {
        var projection = slice.Projections.Single();
        var transition = projection.Scope!.From.Single();
        var key = new SemanticProjectionValueKey(new SemanticProjectionEventProperty([slice.Events.Single().Properties.Single().Id]));
        return slice with { Projections = [projection with { Scope = projection.Scope with { From = [transition with { UpdateOnly = true, Key = key }] } }] };
    }
}
