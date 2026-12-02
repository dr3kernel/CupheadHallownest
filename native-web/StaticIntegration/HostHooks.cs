using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

static class HostHooks
{
    private const string Hooks = "global::CupheadHallownest.";
    internal static readonly string[] Types =
    [
        "HeroController", "GameManager", "TimeController", "CameraController", "HeroAudioController",
        "HealthManager", "Breakable", "BreakableObject", "BreakablePoleSimple", "VinePlatformCut",
        "BreakableInfectedVine", "BridgeLever"
    ];

    internal static string Rewrite(string typeName, string source)
    {
        var root = ParseCompilationUnit(source);
        RequireValid(root, typeName);
        var before = One(root.Members.OfType<ClassDeclarationSyntax>().Where(t => t.Identifier.ValueText == typeName), typeName);
        var type = before;
        switch (typeName)
        {
            case "HeroController":
                type = Expose(type, "isGameplayScene", "nailChargeTimer", "attackQueuing", "inputHandler",
                    "jumpQueuing", "doubleJumpQueuing", "airDashed", "wallLocked", "dashingDown", "dashCooldownTimer");
                foreach (var method in new[] { "CanWallJump", "CanJump", "CanDoubleJump", "CancelDoubleJump", "CancelBounce" })
                    type = ExposeMethod(type, method);
                foreach (var (method, hook, signature) in new[]
                {
                    ("Start", "HeroStartPatch", ""), ("SceneInit", "HeroSceneInitPatch", ""),
                    ("EnableRenderer", "HeroEnableRendererPatch", ""), ("Respawn", "HeroRespawnIntroPatch", ""),
                    ("FinishedEnteringScene", "HeroEntryCompleteIntroPatch", "bool,bool"), ("HeroDash", "SourceHeroDashPatch", ""),
                    ("DoWallJump", "NativeWallJumpStartPatch", ""), ("CancelJump", "NativeWallJumpEndPatch", "")
                })
                    type = Wrap(type, method, signature, after: $"{hook}.Postfix(this);");
                foreach (var (method, hook, signature, args) in new[]
                {
                    ("Move", "SourceRunPatch", "float", "this, ref $0"), ("CanDash", "SourceCanDashPatch", "", "this"),
                    ("Dash", "SourceDashPatch", "", "this"), ("Jump", "SourceJumpPatch", "", "this"),
                    ("JumpReleased", "SourceJumpReleasePatch", "", "this")
                })
                    type = Wrap(type, method, signature, $"{hook}.Prefix({args}, out var chState);",
                        finish: $"{hook}.Finalizer(this, chState, chError);");
                foreach (var (method, hook, signature, args) in new[]
                {
                    ("DoAttack", "BasicAttackPatch", "","this"), ("Attack", "DirectAttackPatch", "AttackDirection", "this"),
                    ("LookForInput", "EquipmentMovementInputPatch", "", "this"),
                    ("CanNailCharge", "ChargePatch", "", "this, ref chResult"),
                    ("CanNailArt", "NailArtPatch", "", "this, ref chResult"),
                    ("CanTakeDamage", "CupheadProtectionPatch", "", "this, ref chResult")
                })
                    type = Wrap(type, method, signature, run: $"{hook}.Prefix({args})");
                foreach (string method in new[] { "CanCast", "CanFocus", "CanDreamNail", "CanDreamGate", "CanSuperDash", "CanTalk" })
                    type = Wrap(type, method, "", run: $"CupheadAbilityChordPatch.Prefix(this, nameof({method}), ref chResult)");
                type = Wrap(type, "AffectedByGravity", "bool", "NativeGravityRequestPatch.Prefix(this);");
                type = Wrap(type, "FixedUpdate", "", "OriginPhysicsPatch.Prefix(this, out var chState);",
                    after: "OriginPhysicsPatch.Postfix(this);", finish: "OriginPhysicsPatch.Finalizer(this, chState, chError);");
                type = Wrap(type, "CharmUpdate", "", "NativeCharmHealthPatch.Prefix(this, out var chState);",
                    finish: "NativeCharmHealthPatch.Finalizer(chState);");
                type = Wrap(type, "HeroJump", "", "SourceHeroJumpEffectsPatch.Prefix(this, out var chState);",
                    after: "SourceHeroJumpEffectsPatch.Postfix(this, chState);");
                type = Wrap(type, "TakeDamage", "GameObject,CollisionSide,int,int",
                    "OriginHeroDamagePatch.Prefix(this, out var chMasks);|CupheadProtectionScopePatch.Prefix(this, $3, out var chGuard);",
                    after: "OriginHeroDamagePatch.Postfix(this, chMasks);", finish: "CupheadProtectionScopePatch.Finalizer(chGuard);");
                type = Wrap(type, "LookForQueueInput", "", run: "CupheadQueueInputPatch.Prefix(this)",
                    after: "CupheadQueueInputPatch.Postfix(this);", edit: QueueEdges);
                break;
            case "GameManager":
                type = Wrap(type, "SaveGame", "int,Action<bool>", "NativeSaveHealthPatch.Prefix(this, out var chState);",
                    finish: "NativeSaveHealthPatch.Finalizer(this, chState);");
                type = Wrap(type, "FreezeMoment", "int", run: "NativeParryImpactFreezePatch.Prefix($0)");
                break;
            case "TimeController":
                var property = One(type.Members.OfType<PropertyDeclarationSyntax>().Where(p =>
                    p.Identifier.ValueText == "GenericTimeScale"), "TimeController.GenericTimeScale");
                var setter = One(property.AccessorList!.Accessors.Where(s => s.IsKind(SyntaxKind.SetAccessorDeclaration)),
                    "TimeController.GenericTimeScale setter");
                if (setter.Body == null) throw new InvalidDataException("TimeController setter body changed.");
                type = type.ReplaceNode(setter, setter.WithBody(setter.Body.WithStatements(setter.Body.Statements.Insert(0,
                    ParseStatement(Hooks + "ParryTimeFactorPatch.Prefix();\n")))));
                break;
            case "CameraController":
                type = Expose(type, "maxVelocityCurrent", "camTarget", "cam", "yLimit", "yLockMax", "atSceneBounds");
                type = Wrap(type, "LateUpdate", "", "CameraFollowPatch.Prefix(this, out var chState);",
                    finish: "CameraFollowPatch.Finalizer(this, chState, chError);");
                break;
            case "HeroAudioController":
                type = Wrap(type, "PlaySound", "HeroSounds", run: "CupheadHeroAudioPatch.Prefix(this, $0)");
                break;
            case "HealthManager":
                type = Expose(type, "evasionByHitRemaining");
                type = Wrap(type, "NonFatalHit", "bool", "ProjectileEvasionPatch.Prefix(this, out var chState);",
                    after: "ProjectileEvasionPatch.Postfix(this, chState);");
                type = RewriteBody(type, "TakeDamage", "HitInstance", EnemyEffects);
                break;
            case "Breakable":
                type = Expose(type, "isBroken");
                type = RewriteBody(type, "Hit", "HitInstance", BreakableEffects);
                break;
            default:
                type = Expose(type, "activated");
                type = ExposeMethod(type, "OnTriggerEnter2D", "Collider2D");
                break;
        }
        var result = root.ReplaceNode(before, type).ToFullString();
        RequireValid(ParseCompilationUnit(result), typeName);
        return result;
    }

    private static void RequireValid(SyntaxNode root, string context)
    {
        var error = root.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
        if (error != null) throw new InvalidDataException($"{context}: {error}");
    }

    private static T One<T>(IEnumerable<T> candidates, string description)
    {
        var matches = candidates.Take(2).ToArray();
        if (matches.Length != 1) throw new InvalidDataException($"Expected one match for {description} (found {matches.Length}).");
        return matches[0];
    }

    private static MethodDeclarationSyntax Find(ClassDeclarationSyntax type, string name, string signature) =>
        One(type.Members.OfType<MethodDeclarationSyntax>().Where(m => m.Identifier.ValueText == name &&
            string.Join(",", m.ParameterList.Parameters.Select(p => p.Type!.WithoutTrivia().ToString())) == signature),
            $"{type.Identifier.ValueText}.{name}({signature})");

    private static SyntaxTokenList Expose(SyntaxTokenList modifiers, string member)
    {
        if (modifiers.Any(SyntaxKind.PublicKeyword) || modifiers.Any(SyntaxKind.InternalKeyword)) return modifiers;
        var token = One(modifiers.Where(m => m.IsKind(SyntaxKind.PrivateKeyword) || m.IsKind(SyntaxKind.ProtectedKeyword)), member);
        return modifiers.Replace(token, Token(token.LeadingTrivia, SyntaxKind.InternalKeyword, token.TrailingTrivia));
    }

    private static ClassDeclarationSyntax Expose(ClassDeclarationSyntax type, params string[] fields)
    {
        foreach (string name in fields)
        {
            var field = One(type.Members.OfType<FieldDeclarationSyntax>().Where(f =>
                f.Declaration.Variables.Any(v => v.Identifier.ValueText == name)), $"{type.Identifier.ValueText}.{name}");
            type = type.ReplaceNode(field, field.WithModifiers(Expose(field.Modifiers, name)));
        }
        return type;
    }

    private static ClassDeclarationSyntax ExposeMethod(ClassDeclarationSyntax type, string name, string signature = "")
    {
        var method = Find(type, name, signature);
        return type.ReplaceNode(method, method.WithModifiers(Expose(method.Modifiers, name)));
    }

    private static ClassDeclarationSyntax RewriteBody(ClassDeclarationSyntax type, string name, string signature,
        Func<MethodDeclarationSyntax, BlockSyntax> edit)
    {
        var method = Find(type, name, signature);
        return type.ReplaceNode(method, method.WithBody(edit(method)));
    }

    private static ClassDeclarationSyntax Wrap(ClassDeclarationSyntax type, string name, string signature,
        string? before = null, string? run = null, string? after = null, string? finish = null,
        Func<MethodDeclarationSyntax, BlockSyntax>? edit = null)
    {
        var method = Find(type, name, signature);
        if (method.Body == null || method.TypeParameterList != null ||
            method.ParameterList.Parameters.Any(p => p.Modifiers.Count != 0) ||
            method.Modifiers.Any(m => m.Kind() is not (SyntaxKind.PublicKeyword or SyntaxKind.PrivateKeyword or
                SyntaxKind.ProtectedKeyword or SyntaxKind.InternalKeyword or SyntaxKind.StaticKeyword)))
            throw new InvalidDataException($"Unsupported declaration for {type.Identifier}.{name}.");
        var arguments = method.ParameterList.Parameters.Select(p => p.Identifier.Text).ToArray();
        string Hook(string call)
        {
            for (int i = 0; i < arguments.Length; i++) call = call.Replace("$" + i, arguments[i]);
            return Hooks + call;
        }
        bool returns = method.ReturnType.ToString() != "void";
        string nativeName = "CupheadNative_" + name;
        if (type.Members.OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.ValueText == nativeName))
            throw new InvalidDataException($"Input already has {type.Identifier}.{nativeName}.");
        string invoke = (returns ? "chResult = " : "") + nativeName + "(" + string.Join(", ", arguments) + ");";
        if (run != null) invoke = $"if ({Hook(run)}) {{ {invoke} }}";
        string flow = invoke + (after != null ? "\n" + Hook(after) : "");
        if (finish != null)
        {
            if (finish.Contains("chError", StringComparison.Ordinal))
                flow = "global::System.Exception chError = null;\ntry { " + flow +
                    " } catch (global::System.Exception error) { chError = error; throw; } finally { " + Hook(finish) + " }";
            else
                flow = "try { " + flow + " } finally { " + Hook(finish) + " }";
        }
        string prologue = returns ? method.ReturnType + " chResult = default;\n" : "";
        if (before != null) prologue += string.Join("\n", before.Split('|').Select(Hook)) + "\n";
        var body = (BlockSyntax)ParseStatement("{\n" + prologue + flow + (returns ? "\nreturn chResult;" : "") + "\n}");
        body = body.NormalizeWhitespace().WithTriviaFrom(method.Body);
        var modifiers = method.Modifiers.Where(m => m.IsKind(SyntaxKind.StaticKeyword));
        var native = method.WithAttributeLists(default).WithModifiers(TokenList(Token(SyntaxKind.PrivateKeyword).WithTrailingTrivia(Space)).AddRange(modifiers))
            .WithIdentifier(Identifier(nativeName)).WithBody(edit?.Invoke(method) ?? method.Body)
            .WithLeadingTrivia(EndOfLine("\n"), Whitespace("\t"));
        int index = type.Members.IndexOf(method);
        return type.WithMembers(type.Members.Replace(method, method.WithBody(body)).Insert(index + 1, native));
    }

    private static BlockSyntax QueueEdges(MethodDeclarationSyntax method)
    {
        var body = method.Body!;
        foreach (string action in new[] { "jump", "dash" })
        {
            var query = One(body.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                .Where(n => n.ToString() == $"inputHandler.inputActions.{action}.WasPressed"), "queued " + action + " edge");
            body = body.ReplaceNode(query, ParseExpression($"{Hooks}CupheadQueueInputPatch.Filter{char.ToUpperInvariant(action[0])}{action[1..]}({query}, this)")
                .WithTriviaFrom(query));
        }
        return body;
    }

    private static BlockSyntax EnemyEffects(MethodDeclarationSyntax method)
    {
        var body = method.Body!;
        var cases = One(body.DescendantNodes().OfType<SwitchStatementSyntax>()
            .Where(s => s.Expression.ToString() == "hitInstance.AttackType"), "enemy attack type switch");
        var nail = One(cases.Sections.Where(s => s.Labels.Any(l => l.ToString() == "case AttackTypes.Nail:")), "enemy Nail effects");
        var spell = One(cases.Sections.Where(s => s.Labels.Any(l => l.ToString() == "case AttackTypes.Spell:")), "enemy Spell effects");
        var nailBody = (BlockSyntax)One(nail.Statements, "enemy Nail case body");
        var nailFx = nailBody.Statements.Skip(1).Take(nailBody.Statements.Count - 2).ToArray();
        VerifyFx(nailFx, "strikeNailPrefab", "slashImpactPrefab");
        if (!nailBody.Statements[0].ToString().Contains("SoulGain()", StringComparison.Ordinal) ||
            !nailBody.Statements.Last().IsKind(SyntaxKind.BreakStatement) || spell.Statements.Count != 2 ||
            !spell.Statements[1].IsKind(SyntaxKind.BreakStatement))
            throw new InvalidDataException("Enemy FX continuation changed.");
        VerifyFx(spell.Statements.Take(1), "fireballHitPrefab");
        string guard = Guard("hitInstance");
        var guardedNail = nailBody.WithStatements(List(new[]
            { nailBody.Statements[0], Guarded(guard, nailFx), nailBody.Statements.Last() }));
        var guardedSpell = spell.Statements.Replace(spell.Statements[0], Guarded(guard, spell.Statements.Take(1)));
        return body.ReplaceNode(cases, cases.ReplaceNodes(new[] { nail, spell }, (original, _) =>
            original == nail ? nail.WithStatements(SingletonList<StatementSyntax>(guardedNail)) : spell.WithStatements(guardedSpell)));
    }

    private static BlockSyntax BreakableEffects(MethodDeclarationSyntax method)
    {
        var body = method.Body!;
        var attack = One(body.Statements.OfType<IfStatementSyntax>()
            .Where(s => s.Condition.ToString() == "damageInstance.AttackType == AttackTypes.Spell"), "breakable Spell case");
        var spell = (BlockSyntax)attack.Statement;
        var nail = (BlockSyntax)attack.Else!.Statement;
        VerifyFx(spell.Statements, "spellHitEffectPrefab");
        VerifyFx(nail.Statements.Skip(1), "strikeEffectPrefab", "nailHitEffectPrefab", "SpawnNailHitEffect");
        if (spell.Statements.Count != 1 || nail.Statements.Count != 4 || nail.Statements[0] is not IfStatementSyntax)
            throw new InvalidDataException("Breakable FX continuation changed.");
        string guard = Guard("damageInstance");
        return body.ReplaceNode(attack, attack.WithStatement(spell.WithStatements(SingletonList(Guarded(guard, spell.Statements))))
            .WithElse(attack.Else.WithStatement(nail.WithStatements(List(new[]
                { nail.Statements[0], Guarded(guard, nail.Statements.Skip(1)) })))));
    }

    private static void VerifyFx(IEnumerable<StatementSyntax> statements, params string[] symbols)
    {
        var code = statements.SelectMany(s => s.DescendantTokens()).Select(t => t.ValueText).ToHashSet();
        if (!symbols.All(code.Contains)) throw new InvalidDataException("Effect contract changed: " + string.Join(", ", symbols));
    }

    private static string Guard(string hit) => $"!{Hooks}ProjectileHitPresentation.Suppress(this, {hit}.Source)";

    private static StatementSyntax Guarded(string condition, IEnumerable<StatementSyntax> statements) =>
        IfStatement(ParseExpression(condition), Block(statements)).NormalizeWhitespace().WithTrailingTrivia(EndOfLine("\n"));
}
