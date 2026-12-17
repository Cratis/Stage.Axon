// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Stage.Rendering.Axon.Sdk;

internal static partial class SemanticSurfaceLedger
{
    static void ClassifyScreenplay711(LedgerBuilder rows)
    {
        rows.Warned(["STAGE-AXON-0403"], "STAGE-AXON-0403: matching query filters (ESM v61) and their membership operands (ESM v67) are not translated; a query carrying one emits a throwing handler rather than returning unfiltered rows. Performed queries delegate filtering to their performer." + DegradationModes, "SemanticQueryFilter.Match SemanticConditionOperand.Member");
        rows.Warned(["STAGE-AXON-UNSUPPORTED-SEMANTICS"], "STAGE-AXON-UNSUPPORTED-SEMANTICS: clock mapping sources (ESM v62) are not rendered; AxonUnsupportedSemantics reports the clock operand of every clock expression, and the owning mapping degrades instead of reading a clock." + DegradationModes, "SemanticExpressionKind.Clock SemanticClockExpression.Operand SemanticClockExpression.Type");
        rows.Warned(["STAGE-AXON-UNSUPPORTED-SEMANTICS"], "STAGE-AXON-UNSUPPORTED-SEMANTICS: server-computed query tones (ESM v63) are not rendered; AxonUnsupportedSemantics reports each query with tones, whose rows are returned without the status and tone fields." + DegradationModes, """
            SemanticKeyedQuery.Tones SemanticQueryTone.Field SemanticQueryTone.Cases SemanticQueryTone.Otherwise SemanticQueryTone.ToneField
            SemanticQueryToneCase.Outcome SemanticQueryToneCase.Condition SemanticQueryToneOutcome.Tone SemanticQueryToneOutcome.Label
            """);
        rows.Warned(["STAGE-AXON-UNSUPPORTED-SEMANTICS"], "STAGE-AXON-UNSUPPORTED-SEMANTICS: the authored refusal message of a protected command read (ESM v64) is not rendered; enrolled reads keep the generated not-found message and AxonUnsupportedSemantics reports each read with an authored message." + DegradationModes, "SemanticDecisionRead.Message");
        rows.Warned(["STAGE-AXON-UNSUPPORTED-SEMANTICS"], "STAGE-AXON-UNSUPPORTED-SEMANTICS: no screen emitter; AxonUnsupportedSemantics reports every screen, including data-bound titles (ESM v65) and constant screen data filters (ESM v66)." + DegradationModes, "SemanticScreen.TitleFrom SemanticScreenTitleBinding.Data SemanticScreenTitleBinding.Property SemanticScreenData.Filters");
        rows.Ignored(IgnoredReason.CompilerDiagnostics, "Diagnostic guidance (hint and example text) is compiler reporting metadata, not runtime behavior.", "Diagnostic.Guidance DiagnosticGuidance.Example DiagnosticGuidance.Hint");
    }
}
