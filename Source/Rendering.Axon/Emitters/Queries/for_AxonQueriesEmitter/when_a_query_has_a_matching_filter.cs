// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Emitters.Queries.for_AxonQueriesEmitter;

public class when_a_query_has_a_matching_filter : given.a_query_collision
{
    void Because()
    {
        var property = _model.Properties[0];
        var match = new SemanticComparison(new(property.Id, null), SemanticComparisonOperator.Contains, new(default, new SemanticTextValue("needle")));
        _query = _query with { Filters = [new SemanticQueryFilter(SemanticId.Create(SemanticKind.QueryArgument, "search"), "search", property.Type, default) { Match = match }] };
        Render();
    }

    [Fact] void should_fail_closed_instead_of_returning_unfiltered_rows() => Code("FindTotalHandler").ShouldContain("throw new UnsupportedOperationException(\"STAGE-AXON-0403");
    [Fact] void should_report_the_unsupported_filter() => _context.Degradation.UnsupportedConstructs.Select(diagnostic => diagnostic.Code).ShouldContain("STAGE-AXON-0403");
}
