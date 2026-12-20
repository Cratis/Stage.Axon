// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Cratis.Stage.Rendering.Axon.Emitters.Commands;
using Cratis.Stage.Rendering.Axon.Java;
using Cratis.Stage.Rendering.Axon.Sdk;

namespace Cratis.Stage.Rendering.Axon.Emitters.Automations;

internal sealed class ReactionSpecificationScenario(AxonEmissionContext context, SemanticSpecification specification)
{
    readonly string? _input = new ReactionSpecificationValues(context).Trigger(context.Request.Model.Application.Triggers.Single(candidate => candidate.Id == specification.WhenTrigger!.Trigger), specification.WhenTrigger!);
    readonly string?[] _expected = [.. specification.ThenEvents.Select(new ReactionSpecificationValues(context).Event)];

    // The trigger endpoint is system-only, so only a caller holding the SYSTEM role (or none, which runs as the system) can enter it.
    internal bool CallerAdmitted => specification.GivenCaller is null || (specification.GivenCaller.Authenticated && specification.GivenCaller.Roles.Contains("SYSTEM"));

    internal bool CanEmit => CallerAdmitted && FixturesSupported() && TargetSupported() && _input is not null && _expected.All(value => value is not null);

    internal void Claim(JavaCodeBuilder code) => ReactionJavaReferences.Claim(code, _expected.OfType<string>().Concat(_input is null ? [] : new[] { _input }));

    internal void Emit(JavaCodeBuilder test)
    {
        Caller(test);
        test.Line($"{test.Reference("org.mockito.Mockito")}.when(clock.instant()).thenReturn({test.Reference("java.time.Instant")}.parse({JavaCodeBuilder.StringLiteral(specification.GivenClock ?? "1970-01-01T00:00:00Z")}));")
            .Line($"{test.Reference("org.mockito.Mockito")}.when(clock.getZone()).thenReturn({test.Reference("java.time.ZoneOffset")}.UTC);")
            .Line($"endpoint.execute({ReactionJavaReferences.Expression(test, _input!)}, {test.Reference("org.springframework.security.core.context.SecurityContextHolder")}.getContext().getAuthentication());")
            .Line($"var source = events.source({test.Reference("org.axonframework.eventsourcing.eventstore.SourcingCondition")}.conditionFor({test.Reference("org.axonframework.messaging.eventstreaming.EventCriteria")}.havingAnyTag()));")
            .Block("try", body => body.Line($"var actual = source.filter(entry -> !(entry.message() instanceof {body.Reference("org.axonframework.eventsourcing.eventstore.TerminalEventMessage")})).collect({body.Reference("java.util.ArrayList")}<Object>::new, (items, event) -> items.add(event.payload())).get(5, {body.Reference("java.util.concurrent.TimeUnit")}.SECONDS);")
                .Line($"{body.Reference("org.assertj.core.api.Assertions")}.assertThat(actual).{(specification.ThenEventsInAnyOrder ? "containsExactlyInAnyOrder" : "containsExactly")}({string.Join(", ", _expected.Select(value => ReactionJavaReferences.Expression(body, value!)))});"))
            .Block("finally", body => body.Line("source.close();"));
    }

    void Caller(JavaCodeBuilder test)
    {
        if (specification.GivenCaller is not null)
        {
            CommandFixtureSecurity.CallerReferences(test, specification.GivenCaller);
            return;
        }

        // The trigger endpoint is system-only, so a specification without a modeled caller runs as the system.
        var holder = test.Reference("org.springframework.security.core.context.SecurityContextHolder");
        test.Line($"{holder}.setContext({holder}.createEmptyContext());")
            .Line($"{holder}.getContext().setAuthentication({test.Reference("org.springframework.security.authentication.UsernamePasswordAuthenticationToken")}.authenticated(\"system\", null, {test.Reference("java.util.List")}.of(new {test.Reference("org.springframework.security.core.authority.SimpleGrantedAuthority")}(\"ROLE_SYSTEM\"))));");
    }

    bool FixturesSupported() => specification.GivenIdentity is null && specification.GivenCaller?.UserName is null && NoPriorState() && OnlyEventAssertions() && NoRejection() && NoGeneration() && (specification.ThenNoEvents || !specification.ThenEvents.IsEmpty);

    bool NoPriorState() => specification.GivenEvents.IsEmpty && specification.GivenReadModels.IsEmpty && specification.GivenCaptures.IsEmpty;

    bool OnlyEventAssertions() => specification.ThenReadModels.IsEmpty && specification.ThenAbsentReadModels.IsEmpty && specification.ThenQueries.IsEmpty;

    bool NoRejection() => specification.ThenErrors.IsEmpty && !specification.ThenDenied && specification.ThenReturns is null;

    bool NoGeneration() => specification.GivenGenerated.IsEmpty && specification.WhenClock is null;

    bool TargetSupported()
    {
        var triggers = ScopeSelection.Locate(context.Request.Model.Application).SelectMany(slice => slice.Slice.Reactions).SelectMany(reaction => reaction.Triggers).ToArray();
        if (triggers.Any(trigger => trigger.Kind != SemanticReactionTriggerKind.ApplicationTrigger)) return false;
        return triggers.Count(trigger => trigger.Source == specification.WhenTrigger!.Trigger) == 1;
    }
}
