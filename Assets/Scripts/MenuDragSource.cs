using UnityEngine;
using UnityEngine.EventSystems;

public struct DragPayload
{
    public RuneItem rune;
    public SigilInstance sigil;
    public bool Empty { get { return rune == null && sigil == null; } }
}

public class MenuDragSource : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public SygilUI ui;
    public RuneItem rune;
    public SigilInstance sigil;

    public void OnBeginDrag(PointerEventData e) { ui.BeginDrag(this, e); }
    public void OnDrag(PointerEventData e) { ui.DragMove(e); }
    public void OnEndDrag(PointerEventData e) { ui.EndDrag(); }
}