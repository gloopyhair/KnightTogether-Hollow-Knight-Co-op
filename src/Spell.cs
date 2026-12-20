using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace KnightTogether;
public partial class CoopPlugin
{
    // Only copy the animated sprite from the local pool. The replica never
    // has a collider, damage FSM, physics body or its own spell logic.
    const int MaxSpirits=4;
    sealed class Cast
    {
        public PlayMakerFSM fsm;
        public tk2dSprite sprite;
        public int id;
        public bool upgraded;
    }
    sealed class Spirit
    {
        public tk2dSprite sprite;
        public int id,seq;
    }
    readonly List<Cast> casts=new();
    readonly List<Spirit> specters=new();
    readonly tk2dSprite[] spellSources=new tk2dSprite[2];
    int nextCast;
    static string SpellName(bool upgraded)=>upgraded?"Fireball2 Spiral(Clone)":"Fireball(Clone)";
    void CastState(PlayMakerFSM ui,string next)
    {
        if(next!="Idle")return;
        bool plus=ui.name==SpellName(true);
        if(!plus && ui.name!=SpellName(false))return;
        if(!ui.TryGetComponent<tk2dSprite>(out var sprite))return;
        casts.RemoveAll(a=>!a.fsm || a.fsm==ui || !a.fsm.isActiveAndEnabled);
        if(casts.Count>=MaxSpirits)casts.RemoveAt(0);
        casts.Add(new Cast{fsm=ui,sprite=sprite,id=++nextCast,upgraded=plus});
    }
    void WriteSpirits(BinaryWriter w)
    {
        for(int i=casts.Count-1;i>=0;i--){
            var c=casts[i];
            if(!c.fsm || !c.fsm.isActiveAndEnabled || !c.sprite || c.fsm.ActiveStateName!="Idle")casts.RemoveAt(i);
        }
        w.Write((byte)casts.Count);
        foreach(var c in casts){
            var t=c.sprite.transform;
            w.Write(c.id);w.Write(c.upgraded);w.Write(c.sprite.spriteId);
            Point(w,t.position);Point(w,t.lossyScale);w.Write(c.sprite.FlipX);
        }
    }
    tk2dSprite SpellSource(bool plus)
    {
        int kind=plus?1:0;
        if(!spellSources[kind]){
            foreach(var f in Obj.FindObjectsByType<PlayMakerFSM>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                if(!f || f.FsmName!="Fireball Control")continue;
                if(f.name==SpellName(true))spellSources[1]=f.GetComponent<tk2dSprite>();
                if(f.name==SpellName(false))spellSources[0]=f.GetComponent<tk2dSprite>();
                if(spellSources[0] && spellSources[1])break;
            }
        }
        return spellSources[kind];
    }
    void ReadSpirits(BinaryReader r,int seq)
    {
        int count=r.ReadByte();Check(count<=MaxSpirits);
        for(int i=0;i<count;i++){
            int id=r.ReadInt32();bool plus=r.ReadBoolean();int frame=r.ReadInt32();
            var pos=Point(r);var size=Point(r);bool flip=r.ReadBoolean();
            if(!Good(pos) || Mathf.Abs(size.x)>6 || Mathf.Abs(size.y)>6)continue;
            var src=SpellSource(plus);
            if(!src || src.Collection==null || frame<0 || frame>=src.Collection.spriteDefinitions.Length || src.Collection.spriteDefinitions[frame]==null)continue;
            var copy=specters.Find(a=>a.id==id && a.sprite);
            if(copy==null){
                var obj=new GameObject("Knight Together - "+(plus?"Shade Soul":"Vengeful Spirit"));
                obj.layer=src.gameObject.layer;
                obj.AddComponent<MeshFilter>();
                var mesh=obj.AddComponent<MeshRenderer>();
                var original=src.GetComponent<MeshRenderer>();
                mesh.sortingLayerID=original.sortingLayerID;mesh.sortingOrder=original.sortingOrder;
                var sprite=obj.AddComponent<tk2dSprite>();
                sprite.SetSprite(src.Collection,frame);
                var light=src.transform.Find("white_light");
                if(light && light.TryGetComponent<SpriteRenderer>(out var glow) && glow.sprite){
                    var child=new GameObject("Spirit glow");child.layer=glow.gameObject.layer;
                    child.transform.SetParent(obj.transform,false);
                    child.transform.localPosition=light.localPosition;
                    child.transform.localScale=light.localScale;
                    var effect=child.AddComponent<SpriteRenderer>();
                    effect.sprite=glow.sprite;effect.color=glow.color;effect.sharedMaterial=glow.sharedMaterial;
                    effect.sortingOrder=glow.sortingOrder;effect.sortingLayerID=glow.sortingLayerID;
                }
                copy=new Spirit{sprite=sprite,id=id};
                specters.Add(copy);
            }
            copy.seq=seq;
            if(copy.sprite.spriteId!=frame)copy.sprite.SetSprite(src.Collection,frame);
            if(copy.sprite.FlipX!=flip)copy.sprite.FlipX=flip;
            pos.z=Here.z-.025f;size.z=1;
            copy.sprite.transform.position=pos;copy.sprite.transform.localScale=size;
        }
        for(int i=specters.Count-1;i>=0;i--)if(specters[i].seq!=seq){
            if(specters[i].sprite)Destroy(specters[i].sprite.gameObject);
            specters.RemoveAt(i);
        }
    }
    void ClearSpirits()
    {
        casts.Clear();ClearSpecters();
    }
    void ClearSpecters()
    {
        foreach(var s in specters)if(s.sprite)Destroy(s.sprite.gameObject);
        specters.Clear();
    }
}