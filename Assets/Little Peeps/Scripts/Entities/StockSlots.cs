namespace LittlePeeps
{
    // How many of a store's slots on screen show what it holds: none for none, every slot only when full, the
    // rest spread evenly in between — the first item already shows one. The mill's crates in its yard (MillView),
    // the goods on the market's stalls (MarketStockView): a slot you see is something there to take, and the full
    // look is a full store, so nothing "almost full" passes for full.
    public static class StockSlots
    {
        public static int Shown(int stored, int capacity, int slots)
        {
            if (stored <= 0 || slots <= 0) return 0;
            if (stored >= capacity || capacity <= 1) return slots;
            return 1 + (stored - 1) * (slots - 1) / (capacity - 1);
        }
    }
}
