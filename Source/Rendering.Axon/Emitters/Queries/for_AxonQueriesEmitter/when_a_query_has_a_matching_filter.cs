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
        var text = new SemanticTypeReference(SemanticTypeReferenceKind.Primitive, SemanticPrimitiveType.Text, default, false, false);
        var filterId = SemanticId.Create(SemanticKind.QueryArgument, "search");
        var match = new SemanticComparison(new(_query.KeyProperty!.Value, null), SemanticComparisonOperator.Contains, new(filterId, null));
        _model = _model with { Properties = [.. _model.Properties.Select(property => property.Id == _query.KeyProperty ? property with { Type = text } : property)] };
        _query = _query with
        {
            Cardinality = SemanticQueryCardinality.Many,
            Argument = _query.Argument with { Type = text },
            Filters = [new SemanticQueryFilter(filterId, "search", text, default) { Match = match }]
        };
        Render(versions: _request.Model.SemanticVersion.IsAtLeast(SemanticVersion.V61) ? null : (LanguageVersion.V61, SemanticVersion.V61));
    }

    [Fact] void should_fail_closed_instead_of_returning_unfiltered_rows() => Code("FindTotalHandler").ShouldContain("throw new UnsupportedOperationException(\"STAGE-AXON-0403");
    [Fact] void should_report_the_unsupported_filter() => _context.Degradation.UnsupportedConstructs.Select(diagnostic => diagnostic.Code).ShouldContain("STAGE-AXON-0403");
}
