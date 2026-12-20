namespace TSim.Simulation
{
    /// <summary>
    /// Geri sarma için trenin bir andaki durumu (RingBuffer'da saklanır). Struct: kopyalanır, GC yok.
    /// Sadece tren kavşak virajında değilken kaydedilir (hat + A ucundan mesafe yeri tam belirler).
    /// </summary>
    public struct TrainSnapshot
    {
        public int Edge;              // hangi hatta
        public float DistanceFromA;   // hattın A ucundan kaç metre
        public bool NoseTowardB;      // burun hangi uca bakıyor
        public float Odometer;        // vagon izinin sayacı (vagonlar da geri gelsin)
    }
}
