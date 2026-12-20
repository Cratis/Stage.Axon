// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Specifications;
using Cratis.Stage.Rendering.Axon.Admission;
using Cratis.Stage.Rendering.Axon.Emitters.Projections.for_AxonProjectionsEmitter.given;
using Cratis.Stage.Rendering.Axon.Sdk;
using Xunit;

namespace Cratis.Stage.Rendering.Axon.Emitters.Commands.for_CommandHandlerEmitter;

public class when_a_requirement_needs_an_unsupported_operand : a_view_request
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    void should_refuse_instead_of_appending_events(bool dynamicOffset)
    {
        var located = ScopeSelection.Select(_request).Single(slice => slice.Slice.Name == "Increase");
        var command = located.Slice.Commands.Single();
        var amount = command.Properties.Single();
        var due = amount with
        {
            Id = SemanticId.Create(SemanticKind.Property, "Increase.due"),
            Name = "due",
            Type = SemanticTypeReference.ForPrimitive(SemanticPrimitiveType.DateTime)
        };
        var comparison = dynamicOffset
            ? new SemanticComparison(
                new(due.Id, null),
                SemanticComparisonOperator.GreaterThanOrEqual,
                new(default, null) { Clock = new(SemanticClockKind.Now, 1, SemanticClockUnit.Minute) { AmountFrom = new(amount.Id) } })
            : new SemanticComparison(
                new(default, null) { Arithmetic = [new(1, new(amount.Id, null)), new(-1, new(default, SemanticValue.Number(1)))] },
                SemanticComparisonOperator.GreaterThanOrEqual,
                new(default, SemanticValue.Number(0)));
        var changed = command with { Properties = dynamicOffset ? [amount, due] : [amount], Requirements = [new(comparison, null)] };
        var application = UpdateSlice(located.Slice.Id, slice => slice with { Commands = [changed] });
        var model = ExecutableSemanticModel.Create(_request.Model.LanguageVersion, _request.Model.SemanticVersion, application);
        var context = new AxonEmissionContext(_request with { Model = model }, new(_request.Profile));
        new AxonCommandsEmitter().Emit(context);

        var handler = Text(context.Artifacts.Single(artifact => artifact.Sources.Contains(command.Id) && artifact.RelativePath.EndsWith("/IncreaseHandler.java", StringComparison.Ordinal)));
        handler.ShouldContain($"throw new UnsupportedOperationException(\"{AxonRefusalCodes.UnsupportedSemantics}:");
        handler.ShouldNotContain("appender.append(");
        context.Degradation.UnsupportedConstructs.Where(diagnostic => diagnostic.Artifact == command.Id).Select(diagnostic => diagnostic.Code).ShouldContain(AxonRefusalCodes.UnsupportedSemantics);
    }
}
