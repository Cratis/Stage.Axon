// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Stage.Rendering.Axon.Sdk;

internal static partial class SemanticSurfaceLedger
{
    static void ClassifyScreenplay736(LedgerBuilder rows)
    {
        const string unsupported = "STAGE-AXON-UNSUPPORTED-SEMANTICS";
        const string authorization = "STAGE-AXON-AUTHORIZATION";
        rows.Warned(
            [unsupported, "STAGE-AXON-0307"],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS; STAGE-AXON-0307: Projection templates (V68) are reported; unsupported mappings do not calculate a replacement value." + DegradationModes,
            "SemanticProjectionValueKind.Template SemanticProjectionTemplate.Parts SemanticProjectionTemplatePart.Text SemanticProjectionTemplatePart.Value");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Dynamic clock offsets (V69) are reported with the enclosing unsupported clock operand." + DegradationModes,
            "SemanticClockOperand.AmountFrom SemanticClockAmountReference.Property SemanticClockAmountReference.Read");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Condition arithmetic (V70) is reported; affected command requirements refuse execution rather than testing an unadjusted value." + DegradationModes,
            "SemanticConditionOperand.Arithmetic SemanticArithmeticTerm.Sign SemanticArithmeticTerm.Operand");
        rows.Warned(
            [authorization],
            "STAGE-AXON-AUTHORIZATION: Fixed query row predicates (V71) deny endpoint and handler access rather than returning unfiltered rows." + DegradationModes,
            "SemanticKeyedQuery.Where");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Query calendars (V72) are reported; calendar metadata is not emitted." + DegradationModes,
            "SemanticKeyedQuery.Calendar");
        rows.Warned(
            ["STAGE-AXON-0801"],
            "STAGE-AXON-0801: Interval constraints (V73) are not implemented; event writers subject to the constraint fail closed." + DegradationModes,
            """
            SemanticConstraintKind.NonOverlappingInterval SemanticConstraintTarget.Interval SemanticConstraintInterval.Start SemanticConstraintInterval.End SemanticConstraintInterval.Length
            SemanticIntervalLength.Amount SemanticIntervalLength.Property SemanticIntervalLength.Unit SemanticConstraint.Buffer SemanticConstraintBuffer.Before SemanticConstraintBuffer.After
            """);
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Rehearsals (V74/V77) are reported and cannot be selected or override policy or availability on this target." + DegradationModes,
            """
            SemanticApplication.Rehearsals SemanticRehearsal.Name SemanticRehearsal.Grants SemanticRehearsal.Suspends SemanticRehearsal.Description SemanticRehearsal.Availability SemanticRehearsal.Policy SemanticRehearsal.Overrides
            SemanticRehearsalOverrides.Permission SemanticAvailabilityOverridePermission.Narrow SemanticAvailabilityOverridePermission.Widen SemanticRehearsalOverrides.Availability SemanticRehearsalOverrides.Policy
            """);
        rows.Warned(
            [unsupported, "STAGE-AXON-0106"],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS; STAGE-AXON-0106: Stream-scoped and reducer decision reads (V75) fail protected-read enrollment and block the owning command." + DegradationModes,
            "SemanticDecisionRead.Stream SemanticDecisionRead.Reducer");
        rows.Warned(
            [unsupported, "STAGE-AXON-0310", authorization],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS; STAGE-AXON-0310; STAGE-AXON-AUTHORIZATION: Passive per-stream read models (V75) are reported; their projectors are not registered and their queries deny access." + DegradationModes,
            "SemanticReadModel.Stream");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Workflows (V76), graph operations (V79) and graph authorization scenarios (V83) are reported as unsupported; no entry points or tests for them are emitted." + DegradationModes,
            "SemanticWorkflow.Id SemanticWorkflowNode.Id SemanticGraphQuery.Id SemanticGraphQuery.DeclaringSlice SemanticGraphSpecification.GivenCaller SemanticGraphSpecification.ThenDenied");
        rows.Ignored(IgnoredReason.Identity, "Workflow address kinds (V76) identify declarations; they do not select executable behavior.", "SemanticKind.Workflow SemanticKind.WorkflowNode");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Role declarations (V78) are reported; Axon does not administer roles or expand role inheritance. Policies requiring an inherited role deny access." + DegradationModes,
            "SemanticApplication.Roles SemanticRole.Name SemanticRole.Carries SemanticRole.OperatorOnly SemanticRole.Description");
        rows.Rendered(
            "Performed query operation declarations (V79) expose the operation id and declaring slice used to refuse inherited availability; the implementation requirement still supplies QueryShape.",
            "SemanticSlice.PerformedQueries SemanticPerformedQuery.Id",
            typeof(AvailabilityGates));
        rows.Ignored(
            IgnoredReason.Identity,
            "The other performed query fields (V79) mirror QueryShape and the resolved requirement address, which QueryPerformer already consumes.",
            "SemanticPerformedQuery.Name SemanticPerformedQuery.ReadModel SemanticPerformedQuery.Cardinality SemanticPerformedQuery.Delivery SemanticPerformedQuery.Arguments SemanticPerformedQuery.Authorization");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Group declarations (V80) are reported; Axon does not manage group membership." + DegradationModes,
            "SemanticApplication.Groups SemanticGroup.Name SemanticGroup.Description");
        rows.Warned(
            [authorization],
            "STAGE-AXON-AUTHORIZATION: Group membership policies (V80), including negated membership, deny access rather than assuming membership or non-membership." + DegradationModes,
            "SemanticGroupCondition.Group");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Identity detail declarations, their value types and sources, and identity detail expressions (V81) are not resolved by Axon." + DegradationModes,
            """
            SemanticTypeReferenceKind.IdentityReadModel SemanticExpressionKind.IdentityDetail SemanticIdentityDetailExpression.Detail SemanticIdentityDetailExpression.Type
            SemanticApplication.Identity SemanticIdentity.Description SemanticIdentity.Details SemanticIdentityDetail.Name SemanticIdentityDetail.Type SemanticIdentityDetail.Source SemanticIdentitySource.$type
            SemanticClaimIdentitySource.Claim SemanticQueryIdentitySource.Query SemanticQueryIdentitySource.By SemanticCodeIdentitySource.RequirementId
            """);
        rows.Warned(
            ["STAGE-AXON-IMPL"],
            "STAGE-AXON-IMPL: No inline body slot places the V81 identity-detail value implementation; unconsumed requirements are reported." + DegradationModes,
            "SemanticImplementationRole.IdentityDetailValue");
        rows.Warned(
            ["STAGE-AXON-0310"],
            "STAGE-AXON-0310: An update-only projection handler (V82) cannot be approximated by upsert; its projector is not registered." + DegradationModes,
            "SemanticProjectionFrom.UpdateOnly");
        rows.Warned(
            [authorization],
            "STAGE-AXON-AUTHORIZATION: Caller-sourced query keys (V83) deny endpoint and handler access rather than trusting client input. The authored user name used to exercise these keys is not bound." + DegradationModes,
            "SemanticReadModelQueryArgument.Source SemanticQueryKeyPart.Source SemanticQueryArgumentSource.IdentityId SemanticQueryArgumentSource.IdentityUserName");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Specifications that require a caller user name (V83) are reported because Axon cannot bind that fixture." + DegradationModes,
            "SemanticCaller.UserName");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Screens are reported as unsupported, including screen dialog parameters (V84)." + DegradationModes,
            "SemanticScreenNavigation.Parameters SemanticScreenNavigationParameter.Name SemanticScreenNavigationParameter.Argument SemanticScreenNavigationParameter.From");
        rows.Warned(
            [unsupported],
            "STAGE-AXON-UNSUPPORTED-SEMANTICS: Specification audit identities (V85) are reported, and examples that depend on them are not emitted as passing native tests." + DegradationModes,
            "SemanticSpecification.GivenIdentity SemanticSpecificationIdentity.Subject SemanticSpecificationIdentity.Name SemanticSpecificationIdentity.UserName");
    }
}
