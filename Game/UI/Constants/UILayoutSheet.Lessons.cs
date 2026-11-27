/* ----- ----- ----- ----- */
// UILayoutSheet.Lessons.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.2
/* ----- ----- ----- ----- */

using Engine.UI.Constants.Core;
using Engine.UI.Models;

namespace Chinese_Chess_v3.Game.UI.Constants
{
    public static partial class UILayoutSheet
    {
        public static class Lessons
        {
            private const float Margin = UILayoutConstants.Lessons.Margin;
            private const float Gap = UILayoutConstants.Lessons.Gap;
            public static readonly UILayoutStyle Screen = Menus.Screen;
            public static readonly UILayoutStyle InsetFrame = Menus.Screen with
            {
                Left = Margin, Right = Margin, Top = Margin, Bottom = Margin,
                Width = LayoutSize.Stretch, Height = LayoutSize.Stretch,
            };
            public static readonly UILayoutStyle KeepMainMenu = Submenu.Panel;
            public static readonly UILayoutStyle Content = new()
            {
                PositionMode = PositionMode.Absolute, Left = Margin, Right = Margin,
                Top = UILayoutConstants.Lessons.ContentTop, Bottom = UILayoutConstants.Lessons.ContentBottom,
                Width = LayoutSize.Stretch, Height = LayoutSize.Stretch,
                Container = LayoutContainer.Flex, FlexDirection = FlexDirection.Row, ColumnGap = Gap,
            };
            public static readonly UILayoutStyle Title = new()
            {
                PositionMode = PositionMode.Absolute, Left = Margin, Right = Margin, Top = Margin,
                Width = LayoutSize.Stretch, Height = LayoutSize.Fixed(UILayoutConstants.Lessons.TitleHeight),
            };
            public static readonly UILayoutStyle Text = new()
            {
                PositionMode = PositionMode.Flow,
                Width = LayoutSize.Percent(UILayoutConstants.Lessons.ColumnFraction), Height = LayoutSize.Stretch,
                FlexGrow = 1, FlexShrink = 1, MinWidth = 0,
                Container = LayoutContainer.Flex, FlexDirection = FlexDirection.Column,
                RowGap = UILayoutConstants.Lessons.SectionGap, Overflow = OverflowMode.Hidden,
            };
            public static readonly UILayoutStyle Column = new()
            {
                PositionMode = PositionMode.Flow,
                Width = LayoutSize.Percent(UILayoutConstants.Lessons.ColumnFraction), Height = LayoutSize.Stretch,
                FlexGrow = 1, FlexShrink = 1, MinWidth = 0,
                MaxWidth = UILayoutConstants.Lessons.BoardColumnWidth,
                Container = LayoutContainer.Flex, FlexDirection = FlexDirection.Column, RowGap = Gap,
            };
            public static readonly UILayoutStyle Section = new()
            {
                PositionMode = PositionMode.Flow, Width = LayoutSize.Stretch, Height = LayoutSize.Auto,
                FlexShrink = 0, Container = LayoutContainer.Flex, FlexDirection = FlexDirection.Column,
                RowGap = UILayoutConstants.Lessons.HeadingGap,
            };
            public static readonly UILayoutStyle Paragraph = new()
            {
                PositionMode = PositionMode.Flow, Width = LayoutSize.Stretch, Height = LayoutSize.Auto, FlexShrink = 0,
            };
            public static readonly UILayoutStyle Paragraphs = Section with { RowGap = UILayoutConstants.Lessons.ParagraphGap };
            public static readonly UILayoutStyle Heading = Paragraph with { MinHeight = UILayoutConstants.Lessons.HeadingMinHeight };
            public static readonly UILayoutStyle Board = Paragraph with
            {
                Height = LayoutSize.Fixed(UILayoutConstants.Lessons.BoardHeight), FlexGrow = 1, FlexShrink = 1,
                MinHeight = UILayoutConstants.Lessons.BoardMinHeight,
            };
            public static readonly UILayoutStyle Caption = Paragraph with { MinHeight = UILayoutConstants.Lessons.CaptionMinHeight };
            public static readonly UILayoutStyle Row = new()
            {
                PositionMode = PositionMode.Flow, Width = LayoutSize.Stretch,
                Height = LayoutSize.Fixed(UILayoutConstants.Lessons.FooterHeight), FlexShrink = 0,
                Container = LayoutContainer.Flex, FlexDirection = FlexDirection.Row, JustifyContent = JustifyContent.SpaceBetween,
            };
            public static readonly UILayoutStyle Footer = Row with
            {
                PositionMode = PositionMode.Absolute, Left = Margin, Right = Margin, Bottom = Margin,
            };
            public static readonly UILayoutStyle Button = new()
            {
                PositionMode = PositionMode.Flow, Width = LayoutSize.Percent(UILayoutConstants.Lessons.ButtonFraction), Height = LayoutSize.Stretch,
            };
        }
    }
}
