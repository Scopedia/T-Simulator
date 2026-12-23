using TSim.Collections;

namespace TSim.Simulation
{
    /// <summary>Ray üzerinde yapılabilen, geri alınabilen bir değişiklik (Command deseni).</summary>
    public interface ITrackCommand
    {
        void Do();
        void Undo();
        int Cost { get; }   // bu değişiklik kaç para tutuyor (geri alınınca iade)
    }

    /// <summary>Eski (paslı) bir hattı onarır: hat kullanıma açılır. Undo: hat yeniden kapanır.</summary>
    public sealed class RepairTrackCommand : ITrackCommand
    {
        private readonly RailNetwork _net;
        private readonly int _edge;

        public RepairTrackCommand(RailNetwork net, int edge, int cost)
        {
            _net = net;
            _edge = edge;
            Cost = cost;
        }

        public int Edge => _edge;
        public int Cost { get; }

        public void Do() => _net.SetUsable(_edge, true);
        public void Undo() => _net.SetUsable(_edge, false);
    }

    /// <summary>
    /// Ray düzenleme geçmişi: iki yığın. Yapılanlar _undo'da, geri alınanlar _redo'da.
    /// Execute / Undo / Redo hepsi O(1) (komutun kendi işi hariç).
    /// </summary>
    public sealed class TrackEditHistory
    {
        private readonly ArrayStack<ITrackCommand> _undo = new ArrayStack<ITrackCommand>(16);
        private readonly ArrayStack<ITrackCommand> _redo = new ArrayStack<ITrackCommand>(16);

        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;

        /// <summary>Komutu uygula ve geçmişe ekle. Yeni bir iş yapılınca "ileri al" listesi silinir.</summary>
        public void Execute(ITrackCommand command)
        {
            command.Do();
            _undo.Push(command);
            while (_redo.TryPop(out _)) { }
        }

        /// <summary>Son yapılanı geri al. Geri alınacak bir şey yoksa false.</summary>
        public bool Undo(out ITrackCommand command)
        {
            if (!_undo.TryPop(out command)) return false;
            command.Undo();
            _redo.Push(command);
            return true;
        }

        /// <summary>Son geri alınanı yeniden yap. Yoksa false.</summary>
        public bool Redo(out ITrackCommand command)
        {
            if (!_redo.TryPop(out command)) return false;
            command.Do();
            _undo.Push(command);
            return true;
        }
    }
}