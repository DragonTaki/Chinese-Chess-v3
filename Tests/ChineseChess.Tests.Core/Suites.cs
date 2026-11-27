using Xunit;

namespace ChineseChess.Tests.Core
{
    public sealed class BaselineSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            P.Baseline(ref failures);
            return failures;
        });
    }

    public sealed class AiOpeningBookSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::AiOpeningBookTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class AiOpponentSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::AiOpponentTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class AiSetupSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::AiSetupTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class AiSuite
    {
        [Fact]
        [Trait("Category", "Slow")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::AiTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class AuditCoreSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::AuditCoreTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class CatalogSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::CatalogTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class CheckSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::CheckTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class CheckboxSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::CheckboxTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class DarkChessSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::DarkChessTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class DebugSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::DebugTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class DecisionSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::DecisionTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class EndgameMateSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::EndgameMateTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class EndgameSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::EndgameTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class ExtraSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::ExtraTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class FixSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::FixTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class FrameStyleSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::FrameStyleTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class HangingSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::HangingTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class JieqiSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::JieqiTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class LangSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::LangTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class LogLineBackgroundSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::LogLineBackgroundTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class MainMenuSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::MainMenuTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class MenuAccentSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::MenuAccentTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class MenuSpacingSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::MenuSpacingTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class NotationSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::NotationTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class OnlineMappingSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::OnlineMappingTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class OpeningCatalogSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::OpeningCatalogTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class OpeningSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::OpeningTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class OrientationSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::OrientationTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class OwnCaptureSuicideSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::OwnCaptureSuicideTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class PaletteSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::PaletteTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class PreGameSetupSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::PreGameSetupTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class RemoteModeSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::RemoteModeTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class ResolverSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::ResolverTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class RestartSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::RestartTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class RulesHostSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::RulesHostTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class SaveSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::SaveTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class ScrollMathSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::ScrollMathTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class ScrollRealSimSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::ScrollRealSimTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class ScrollWheelSimSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::ScrollWheelSimTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class SettingsMenuSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::SettingsMenuTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class SettingsSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::SettingsTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class StyleCatalogSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::StyleCatalogTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class TacticalSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::TacticalTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class ThreeKingdomsSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::ThreeKingdomsTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class UndoSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::UndoTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class ViewModelSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::ViewModelTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class WheelRoutingSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::WheelRoutingTests.Run(ref failures);
            return failures;
        });
    }

    public sealed class WidgetMathSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() =>
        {
            Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach();
            Engine.Localization.Lang.Load(System.IO.Path.Combine(TestPaths.Repository, "Assets", "Lang"));
            int failures = 0;
            global::WidgetMathTests.Run(ref failures);
            return failures;
        });
    }

}
