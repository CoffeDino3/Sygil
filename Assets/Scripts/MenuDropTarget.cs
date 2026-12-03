using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MenuDropTarget : MonoBehaviour, IDropHandler
{
    public SygilUI ui;
    public Image border;
    public Color baseColor;
    public Color highlightColor;
    public System.Func<DragPayload, string> check;
    public System.Action<DragPayload> onDrop;

    public string Check(DragPayload p)
    {
        return check == null ? null : check(p);
    }

    public void SetHighlight(bool on)
    {
        if (border != null) border.color = on ? highlightColor : baseColor;
    }

    public void OnDrop(PointerEventData e)
    {
        DragPayload p = ui.CurrentDrag;
        if (p.Empty) return;
        string why = Check(p);
        if (why != null)
        {
            ui.Toast(why);
            return;
        }
        if (onDrop != null) onDrop(p);
    }
}