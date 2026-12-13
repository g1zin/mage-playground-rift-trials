using System;
using UnityEngine;
using UnityEngine.UI;

// Event driven: there is no Update loop and no hierarchy scan per frame.
[DisallowMultipleComponent]
public sealed class RiftLocalizedLabel : MonoBehaviour
{
    Func<string> getter;
    Text target;
    string last;
    bool preserveExternalWrites;
    public void Configure(Func<string> value,bool guard)
    {
        target=GetComponent<Text>();getter=value;preserveExternalWrites=guard;last=target.text;Refresh();
    }
    void OnEnable(){RiftText.Changed+=Refresh;if(getter!=null)Refresh();}
    void OnDisable(){RiftText.Changed-=Refresh;}
    void Refresh()
    {
        if(target==null||getter==null)return;
        if(preserveExternalWrites&&target.text!=last)return;
        target.text=last=getter();
    }
}
