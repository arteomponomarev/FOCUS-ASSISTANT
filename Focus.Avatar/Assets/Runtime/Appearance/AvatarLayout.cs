namespace Focus.Avatar
{
    internal enum AvatarLayout { Full, Compact, Minimal }

    internal static class AvatarLayouts
    {
        internal static (int Width, int Height) Size(AvatarLayout mode) => mode switch
        {
            AvatarLayout.Compact => (290, 104),
            AvatarLayout.Minimal => (168, 60),
            _ => (400, 478)
        };
    }
}
