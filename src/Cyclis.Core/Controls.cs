namespace Cyclis.Core
{
    /// <summary>Player input for one update.</summary>
    public struct Controls
    {
        public int Move;      // slots this update: + is clockwise
        public bool Rotate;
        public bool SoftDrop; // held
        public bool HardDrop;
    }
}
