/* ----- ----- ----- ----- */
// LessonLayoutAndScrollTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Linq;

using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.UI.Constants;
using Chinese_Chess_v3.Game.UI.Menus.CategoryListMenu;
using Engine.Mathematics;
using Engine.Platform;
using Engine.Timing;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Interfaces;
using Engine.UI.Infrastructure;
using Engine.UI.Input;
using Engine.UI.Utils;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ChineseChess.Tests.Lessons
{
    public sealed class LessonLayoutAndScrollTests
    {
        private sealed class MouseEvent : IMouseEvent
        {
            public float X { get; set; } = 100f;
            public float Y { get; set; } = 100f;
            public Vector2F Location => new(X, Y);
            public int Delta { get; set; }
        }

        [Theory]
        [InlineData(500f)]
        [InlineData(100f)]
        public void DisabledOverscrollClampsWheelDragAndInertia(float contentHeight)
        {
            using var services = new ServiceCollection()
                .AddSingleton<IUiFactory, UiFactory>()
                .AddSingleton<IScrollInputHandler, ScrollInputHandler>()
                .AddSingleton<NavigationManager>().BuildServiceProvider();
            var input = services.GetRequiredService<IScrollInputHandler>();
            using var root = new UIRootNode { Size = new Vector2F(1200f, 840f) };
            var scroll = services.GetRequiredService<IUiFactory>().CreateScrollContainer();
            root.AddChild(scroll);
            scroll.Size = new Vector2F(300f, 200f);
            scroll.ContentHeight = contentHeight;
            Assert.True(scroll.AllowOverscroll);
            scroll.ScrollY = 50f;
            scroll.ClampToOverscrollRange();
            Assert.Equal(50f, scroll.ScrollY);
            scroll.AllowOverscroll = false;
            scroll.ClampToOverscrollRange();
            Assert.Equal(0f, scroll.ScrollY);
            scroll.ScrollY = -1000f;
            Assert.Equal(scroll.MinNormalScrollY, scroll.ScrollY);

            var previousTimer = GlobalTime.Timer;
            var timer = new ManualTimerProvider();
            timer.Start();
            GlobalTime.Timer = timer;
            try
            {
                foreach (int direction in new[] { 1, -1 })
                {
                    scroll.ScrollY = direction > 0 ? 0f : scroll.MinNormalScrollY;
                    Assert.True(input.OnMouseWheel(new MouseEvent { Delta = direction * 120 }));
                    Assert.InRange(scroll.ScrollY, scroll.MinNormalScrollY, 0f);
                    Assert.True(input.OnMouseDown(new MouseEvent()));
                    Assert.True(input.OnMouseMove(new MouseEvent { Y = 100f + direction * 1000f }));
                    Assert.InRange(scroll.ScrollY, scroll.MinNormalScrollY, 0f);
                    input.CancelDrag();
                    scroll.Wheel.Release();
                    scroll.ScrollHandler.StartInertia(direction * 2000f);
                    for (int frame = 0; frame < 60; frame++)
                    {
                        timer.Tick(1f / 60f);
                        scroll.Update();
                        scroll.Physics.SmoothUpdate();
                        input.EndFrame();
                        Assert.InRange(scroll.ScrollY, scroll.MinNormalScrollY, 0f);
                    }
                    Assert.Equal(direction > 0 ? 0f : scroll.MinNormalScrollY, scroll.ScrollY);
                }
            }
            finally { GlobalTime.Timer = previousTimer; }
        }

        [Fact]
        public void WheelOverscrollRemainsEnabledByDefaultAndCanEaseToHardEdges()
        {
            var wheel = new WheelOverscroll();
            Assert.Equal(30f, wheel.Push(0f, 30f, 500f, 200f));
            wheel.Release();
            float offset = -150f;
            for (int index = 0; index < 20; index++)
                offset = wheel.Push(offset, -30f, 500f, 200f, allowOverscroll: false);
            Assert.Equal(-300f, wheel.Target);
            for (int frame = 0; frame < 60; frame++)
            {
                wheel.Step(1f / 60f, ref offset, -300f);
                Assert.InRange(offset, -300f, 0f);
            }
            Assert.Equal(-300f, offset);
        }

        [Theory]
        [InlineData(LessonLayout.InsetFrame)]
        [InlineData(LessonLayout.KeepMainMenu)]
        public void FooterGroupsAndBoardFitBothLayouts(LessonLayout layout)
        {
            using var root = new UIRootNode { Size = new Vector2F(1200f, 840f) };
            var panel = new UIButtonRow();
            panel.LayoutRules.Apply(layout == LessonLayout.InsetFrame
                ? UILayoutSheet.Lessons.InsetFrame : UILayoutSheet.Lessons.KeepMainMenu);
            root.AddChild(panel);
            var content = new UIButtonRow();
            content.LayoutRules.Apply(UILayoutSheet.Lessons.Content);
            panel.AddChild(content);
            var text = new UIButtonRow();
            text.LayoutRules.Apply(UILayoutSheet.Lessons.Text);
            content.AddChild(text);
            var column = new UIButtonRow();
            column.LayoutRules.Apply(UILayoutSheet.Lessons.Column);
            content.AddChild(column);
            var board = new UIButtonRow();
            board.LayoutRules.Apply(UILayoutSheet.Lessons.Board);
            column.AddChild(board);
            var caption = new UIButtonRow();
            caption.LayoutRules.Apply(UILayoutSheet.Lessons.Caption);
            column.AddChild(caption);
            var frames = new UIButtonRow();
            frames.LayoutRules.Apply(UILayoutSheet.Lessons.Row);
            column.AddChild(frames);
            var chapters = new UIButtonRow();
            chapters.LayoutRules.Apply(UILayoutSheet.Lessons.Footer);
            panel.AddChild(chapters);
            foreach (var row in new[] { frames, chapters })
                for (int index = 0; index < 3; index++)
                {
                    var button = new UIButtonRow();
                    button.LayoutRules.Apply(UILayoutSheet.Lessons.Button);
                    row.AddChild(button);
                }
            root.PerformLayout();
            var frameBounds = frames.GetCurrentAbsoluteBounds().ToRectangleF();
            var chapterBounds = chapters.GetCurrentAbsoluteBounds().ToRectangleF();
            Assert.True(chapterBounds.Top - frameBounds.Bottom >= UILayoutConstants.Lessons.FooterGroupGap - 1f);
            Assert.True(board.Size.Y >= UILayoutConstants.Lessons.BoardMinHeight);
            Assert.True(text.Size.X > 0f);
            Assert.True(text.GetCurrentAbsoluteBounds().ToRectangleF().Right <= board.GetCurrentAbsoluteBounds().ToRectangleF().Left);
            Assert.True(board.GetCurrentAbsoluteBounds().ToRectangleF().Right <= panel.GetCurrentAbsoluteBounds().ToRectangleF().Right);
            foreach (var row in new[] { frames, chapters })
            {
                var bounds = row.GetCurrentAbsoluteBounds().ToRectangleF();
                var buttons = row.Children.Select(child => child.GetCurrentAbsoluteBounds().ToRectangleF()).ToArray();
                Assert.All(buttons, button => Assert.True(button.Width > 0f && button.Left >= bounds.Left && button.Right <= bounds.Right + 1f));
                Assert.True(buttons[0].Right <= buttons[1].Left && buttons[1].Right <= buttons[2].Left);
            }
        }
    }
}
