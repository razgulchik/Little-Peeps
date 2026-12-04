using UnityEngine;

namespace LittlePeeps
{
    // The goods on the market's stalls. Presentation only: reads MarketStock.Stocked every frame and never writes
    // to it, so removing this component leaves the mechanic untouched. Sits on the market's root, next to
    // MarketStock, like every view; the goods are wired in.
    //
    // One heap of goods per stall, put out in order: every heap means full stalls, the first item already puts
    // one out, and the last heap comes only with the last item (StockSlots — the rule of the mill's crates). Bare
    // stalls are a market with nothing to sell, and a hit there is Blocked.
    //
    // Authored for the cold state, which the placement ghost and the construction blueprint show (the same
    // prefab with this behaviour off): every heap off — bare stalls, the way a new market opens. The heaps are
    // children of the prefab, there from the start, so the sale tint finds them like any other renderer.
    public class MarketStockView : MonoBehaviour
    {
        [Tooltip("The goods on each stall, in the order they are put out: the last one goes first when the " +
                 "market sells. Off in the prefab.")]
        [SerializeField] private GameObject[] stalls;

        private MarketStock stock;
        private int shown = -1;      // the items the stalls show; none yet, so the first frame sets them

        private void Awake()
        {
            stock = GetComponentInParent<MarketStock>();
            if (stock == null)
                Debug.LogError($"MarketStockView on '{name}' has no MarketStock above it in the hierarchy.", this);
            stalls ??= new GameObject[0];
        }

        private void Update()
        {
            if (stock == null || stock.Stocked == shown) return;

            shown = stock.Stocked;
            int heaps = StockSlots.Shown(shown, stock.Capacity, stalls.Length);
            for (int i = 0; i < stalls.Length; i++)
                if (stalls[i] != null) stalls[i].SetActive(i < heaps);
        }
    }
}
