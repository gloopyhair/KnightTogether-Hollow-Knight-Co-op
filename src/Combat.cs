using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using GlobalEnums;
namespace KnightTogether;
public partial class CoopPlugin
{
    sealed class Mob
    {
        public int id,hp;
        public HealthManager actor;
        public string name,key;
        public Vector3 pos;
        public bool gone,looked;
        public float seen,pose,angle;
        public int orientation;
        public Vector3 velocity;
        public Rigidbody2D body;
        public tk2dSprite sprite;
        public SpriteRenderer image;
    }
    readonly Dictionary<int,Mob> mobs=new();
    readonly Dictionary<HealthManager,Mob> actors=new();
    readonly List<Mob> moving=new();
    readonly Dictionary<GeoControl,float> drops=new();
    readonly List<(Vector3 p,int value,float until)> claimed=new();
    static GeoControl.Size SizeOf(GeoControl item)=>Modding.ReflectionHelper.GetField<GeoControl,GeoControl.Size>(item,"size");
    static bool Picked(GeoControl item)=>Modding.ReflectionHelper.GetField<GeoControl,bool>(item,"activated");
    static float PickingFrom(GeoControl item)=>Modding.ReflectionHelper.GetField<GeoControl,float>(item,"pickupStartTime");
    readonly List<GeoControl> removeCoins=new();
    int nextMob,offset;
    float scan;
    bool fromRemote;
    static string MobKey(Transform t)
    {
        string path=t.name;
        for(int i=0;t.parent!=null && i<6;i++){t=t.parent;path=t.name+"/"+path;}
        return path.Length>245?path.Substring(path.Length-245):path;
    }
    // Some bosses attach two HealthManagers to ONE GameObject. Their
    // order in FindObjectsByType is arbitrary across machines.
    static string FoeKey(HealthManager f)
    {
        var siblings=f.GetComponents<HealthManager>();
        int slot=Array.IndexOf(siblings,f);
        return (slot<=0?"":slot.ToString(System.Globalization.CultureInfo.InvariantCulture)+"#")+MobKey(f.transform);
    }
    static bool SameLevel(Component obj)=>obj && GameManager.GetBaseSceneName(obj.gameObject.scene.name)==GameManager.GetBaseSceneName(Scene);
    static bool ActiveFoe(HealthManager f)=>f && f.isActiveAndEnabled && SameLevel(f);
    static void NewFoe(HealthManager __instance)
    {
        if(self==null || !self.live)return;
        if(self.actors.TryGetValue(__instance,out var old)){
            self.actors.Remove(__instance);old.actor=null;
        }
        self.scan=0;
    }
    Mob Track(HealthManager f)
    {
        if(actors.TryGetValue(f,out var m))return m;
        if(!host || !ActiveFoe(f))return null;
        m=new Mob{id=++nextMob,name=f.name,key=FoeKey(f),actor=f,pos=f.transform.position,hp=f.hp};
        actors[f]=m;mobs[m.id]=m;moving.Add(m);Report(m,false);return m;
    }
    void Report(Mob m,bool dead)
    {
        if(!host || !live || m==null || m.gone)return;
        if(m.actor){m.hp=m.actor.hp;m.pos=m.actor.transform.position;}
        m.gone=dead;
        Say(dead?Msg.End:Msg.Foe,w=>{
            w.Write(roomId);w.Write(m.id);w.Write(m.name);w.Write(m.key);
            Point(w,m.pos);w.Write(m.hp);
        });
    }
    static HealthManager normalHit;
    static PlayMakerFSM Stun(HealthManager item)=>Modding.ReflectionHelper.GetField<HealthManager,PlayMakerFSM>(item,"stunControlFSM");
    static void NailStart(HealthManager __instance,out HealthManager __state){__state=normalHit;normalHit=__instance;}
    static void NailEnd(HealthManager __state){normalHit=__state;}
    void ReadImpact(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || wiping || resident!=Scene)return;
        if(!mobs.TryGetValue(r.ReadInt32(),out var m) || !ActiveFoe(m.actor) || m.gone)return;
        Impact(m.actor);
    }
    static void Impact(HealthManager f)
    {
        // Only replay the non-damaging signal. Damage and rewards have exactly
        // one authoritative source, and a DoT tick cannot trigger nail stun.
        if(self.host && IsKnight(f))CheckPhase(f);
        var stun=Stun(f);
        if(stun && stun.isActiveAndEnabled && f.hp>0 && !f.isDead)stun.SendEvent("STUN DAMAGE");
    }
    static void HitStart(HealthManager __instance,out int __state)=>__state=__instance.hp;
    static void HitEnd(HealthManager __instance,int __state)
    {
        if(self==null || !self.live || self.fromRemote || self.wiping || __instance==null || __instance.isDead)return;
        int n=__state-__instance.hp;
        bool knight=IsKnight(__instance);
        if(n<=0 || (__state<=0 && !knight) || !SameLevel(__instance))return;
        var m=self.Track(__instance);
        if(self.host){
            self.Report(m,false);
            if(m!=null && normalHit==__instance && (knight || (__instance.hp>0 && Stun(__instance))))
                self.Say(Msg.Impact,w=>{w.Write(self.roomId);w.Write(m.id);});
            return;
        }
        if(self.roomId<=0 || self.resident!=Scene)return;
        if(__instance.hp<=0 && !knight)__instance.hp=1; // wait for the host's ordered death event
        self.Say(Msg.Strike,w=>{
            w.Write(self.roomId);w.Write(m?.id??0);w.Write(__instance.name);
            w.Write(FoeKey(__instance));Point(w,__instance.transform.position);w.Write(n);w.Write(normalHit==__instance);
        });
    }
    void ReadStrike(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || wiping || resident!=Scene)return;
        int id=r.ReadInt32();string name=Name(r),key=Name(r);Vector3 p=Point(r);int n=r.ReadInt32();bool directHit=r.ReadBoolean();
        if(n<=0 || n>10000)return;
        if(id==0)Scan();
        mobs.TryGetValue(id,out var m);
        if(id==0){
            float dist=36f;
            foreach(var q in moving){
                if(q.gone || !ActiveFoe(q.actor) || q.key!=key)continue;
                float d=(q.actor.transform.position-p).sqrMagnitude;
                if(d<dist){dist=d;m=q;}
            }
        }
        if(m==null || m.name!=name || (m.key!=key && m.actor && m.actor.GetComponents<HealthManager>().Length>1) || m.gone || !ActiveFoe(m.actor) || m.actor.isDead || (m.actor.hp<=0 && !IsKnight(m.actor)))return;
        fromRemote=true;
        try{
            if(IsKnight(m.actor)){
                // n already includes damageOverride (self-stab). Applying that
                // modifier a second time on the other client changes the hit.
                var f=m.actor;
                f.hp=Mathf.Max(-50,f.hp-n);
                if(f.hp<=0)f.Die(null,AttackTypes.Generic,true);
            }else m.actor.ApplyExtraDamage(n);
            if(directHit && m.actor && !m.gone)Impact(m.actor);
        }finally{fromRemote=false;}
        if(!m.gone)Report(m,m.actor==null || m.actor.isDead);
    }
    static void Dying(HealthManager __instance)
    {
        if(self==null || !self.live || self.wiping || __instance.isDead || !SameLevel(__instance))return;
        if(self.host && !(IsKnight(__instance) && __instance.hasSpecialDeath))self.Report(self.Track(__instance),true);
    }
    static void Died(HealthManager __instance)
    {
        if(self!=null && self.live && self.actors.TryGetValue(__instance,out var m) && __instance.isDead)m.gone=true;
    }
    void ReadFoe(BinaryReader r,bool dead)
    {
        if(r.ReadInt32()!=roomId || wiping)return;
        int id=r.ReadInt32();string name=Name(r),key=Name(r);Vector3 p=Point(r);int hp=r.ReadInt32();
        if(id<1 || Math.Abs((long)hp)>2000000 || mobs.Count>4000)return;
        if(!mobs.TryGetValue(id,out var m)){
            mobs[id]=m=new Mob{id=id,name=name,key=key};moving.Add(m);scan=0;
        }
        m.pos=p;m.hp=hp;m.gone=dead;m.seen=Now;
        if(m.actor && Scene==resident && !Movie)ApplyFoe(m);
    }
    void ApplyFoe(Mob m)
    {
        var f=m.actor;if(!ActiveFoe(f) || f.isDead)return;
        if(m.gone){
            f.hp=0;fromRemote=true;
            try{f.Die(null,AttackTypes.Generic,true);}finally{fromRemote=false;}
        }else f.hp=Mathf.Max(IsKnight(f)?-50:1,m.hp);
    }
    void Scan()
    {
        var all=UnityEngine.Object.FindObjectsByType<HealthManager>(FindObjectsSortMode.None);
        if(host){
            foreach(var f in all){
                if(!ActiveFoe(f) || f.isDead)continue;
                var m=Track(f);
                if(m!=null && m.gone && f.hasSpecialDeath && f.hp>0 && m.hp<=0)m.gone=false;
                if(m!=null && m.hp!=f.hp)Report(m,false);
            }
            return;
        }
        foreach(var m in moving){
            if(m.actor || (m.gone && Now-m.seen>4))continue;
            HealthManager match=null;float best=float.MaxValue;
            foreach(var f in all){
                if(!ActiveFoe(f) || f.name!=m.name || f.isDead || actors.ContainsKey(f))continue;
                float diff=((Vector2)f.transform.position-(Vector2)m.pos).sqrMagnitude;
                if(FoeKey(f)!=m.key){
                    if(f.GetComponents<HealthManager>().Length>1)continue;
                    diff+=10000;
                }
                if(diff<best){best=diff;match=f;}
            }
            if(match==null)continue;
            m.actor=match;actors[match]=m;ApplyFoe(m);
        }
    }
    void WritePositions(BinaryWriter w)
    {
        long header=w.BaseStream.Position;w.Write((byte)0);
        int count=0;
        for(int i=0;i<moving.Count && count<30;i++){
            if(offset>=moving.Count)offset=0;
            var m=moving[offset++];var f=m.actor;
            if(m.gone || !ActiveFoe(f))continue;
            count++;
            if(m.body==null)m.body=f.GetComponent<Rigidbody2D>();
            var t=f.transform;
            if(!m.looked){m.looked=true;m.image=f.GetComponent<SpriteRenderer>();m.sprite=f.GetComponent<tk2dSprite>();}
            int bits=(t.localScale.x<0?1:0) | (t.localScale.y<0?2:0) |
                (m.image && m.image.flipX?4:0) | (m.sprite && m.sprite.FlipX?8:0);
            w.Write(m.id);Point(w,t.position);w.Write((byte)bits);
            Point(w,m.body?Vector2.ClampMagnitude(m.body.linearVelocity,80):Vector2.zero);
            w.Write(t.localEulerAngles.z);
        }
        long end=w.BaseStream.Position;
        w.BaseStream.Position=header;w.Write((byte)count);w.BaseStream.Position=end;
    }
    void ReadPositions(BinaryReader r)
    {
        int n=r.ReadByte();Check(n<=30);
        for(int i=0;i<n;i++){
            int id=r.ReadInt32();if(id==0)continue;
            Vector3 p=Point(r);int flags=r.ReadByte();Vector3 v=Point(r);
            float angle=r.ReadSingle();
            if(Mathf.Abs(angle)<=361 && mobs.TryGetValue(id,out var m) && !m.gone){
                m.pos=p;m.orientation=flags;m.velocity=Vector3.ClampMagnitude(v,80);
                m.angle=angle;m.pose=m.seen=Now;
            }
        }
    }
    // Correct after enemy scripts have selected their local facing for the
    // frame. Do not copy attacks or apply damage from the visual correction.
    void LateUpdate()
    {
        if(!live || host || paused || !Beside || !Play || Movie || resident!=Scene || wiping)return;
        float now=Now;
        foreach(var m in moving){
            if(m.gone || !ActiveFoe(m.actor) || m.pose==0 || now-m.pose>.38f || m.actor.isDead)continue;
            if(m.actor.name=="Head" && Scene=="Crossroads_10")continue;
            var t=m.actor.transform;
            if(!m.looked){
                m.looked=true;m.body=m.actor.GetComponent<Rigidbody2D>();
                m.image=m.actor.GetComponent<SpriteRenderer>();m.sprite=m.actor.GetComponent<tk2dSprite>();
            }
            var scale=t.localScale;
            if((scale.x<0)!=((m.orientation&1)!=0))scale.x=-scale.x;
            if((scale.y<0)!=((m.orientation&2)!=0))scale.y=-scale.y;
            if(t.localScale!=scale)t.localScale=scale;
            if(m.image)m.image.flipX=(m.orientation&4)!=0;
            if(m.sprite && m.sprite.FlipX!=((m.orientation&8)!=0))m.sprite.FlipX=(m.orientation&8)!=0;
            var e=t.localEulerAngles;
            if(Mathf.Abs(Mathf.DeltaAngle(e.z,m.angle))>1.5f){e.z=m.angle;t.localEulerAngles=e;}
            var desired=m.pos+Vector3.ClampMagnitude(m.velocity*Mathf.Clamp(now-m.pose+transit,0,.095f),1.2f);
            var pos=t.position;desired.z=pos.z;
            float error=(pos-desired).sqrMagnitude;
            if(error<.0004f)continue;
            var corrected=error>.8f?desired:Vector3.Lerp(pos,desired,1-Mathf.Exp(-Time.unscaledDeltaTime*58));
            if(m.body && m.body.simulated)m.body.position=corrected;
            t.position=corrected;
        }
    }
    static void CoinBorn(GeoControl __instance)
    {
        if(self!=null && self.live){self.drops[__instance]=Now+.25f;self.TagReward(__instance);}
    }
    static int CoinValue(GeoControl c)=>SizeOf(c).value;
    static bool Pickup(GeoControl __instance,Collider2D __0)
    {
        if(self==null || !self.live || !__0.CompareTag("HeroBox"))return true;
        if(self.down || self.wiping || Picked(__instance) || Time.time<PickingFrom(__instance))return false;
        int value=CoinValue(__instance);
        if(value<=0 || self.roomId==0)return true;
        if(self.rewardByCoin.TryGetValue(__instance,out var id))return self.CollectReward(__instance,id);
        var pos=__instance.transform.position;
        self.drops.Remove(__instance);
        self.claimed.Add((pos,value,Now+1.25f));
        self.Say(Msg.Coin,w=>{w.Write(self.roomId);w.Write(value);Point(w,pos);});
        if(self.host)return true;
        __instance.Disable(0);return false;
    }
    void ReadCoin(BinaryReader r)
    {
        if(r.ReadInt32()!=roomId || wiping || resident!=Scene)return;
        int value=r.ReadInt32();var p=Point(r);
        if(value!=1 && value!=5 && value!=25)return;
        if(host && otherScene!=Scene)return;
        GeoControl found=null;float best=12;
        foreach(var pair in drops){
            var coin=pair.Key;
            if(!coin || !coin.isActiveAndEnabled || Picked(coin) || CoinValue(coin)!=value)continue;
            float diff=Vector2.Distance(p,coin.transform.position);
            if(diff<best){found=coin;best=diff;}
        }
        if(found){drops.Remove(found);found.Disable(0);}
        else{
            // A reliable pickup can arrive before an unreliable movement
            // packet. A matching live drop takes precedence over stale position.
            if(host && Vector2.Distance(p,otherPos)>12)return;
            // The same coin may have touched both HeroBoxes before the first
            // message arrived. A drop created only on the guest still pays.
            for(int i=claimed.Count-1;i>=0;i--){
                var item=claimed[i];
                if(item.until>=Now && item.value==value && Vector2.Distance(item.p,p)<12){claimed.RemoveAt(i);return;}
            }
        }
        if(host){Hero.AddGeo(value);ProgressTick(true);}
    }
    void CombatTick()
    {
        if(wiping || Scene!=resident || roomId==0)return;
        if(Now>=scan){
            scan=Now+.28f;Scan();claimed.RemoveAll(x=>x.until<Now);
            removeCoins.Clear();
            foreach(var item in drops)if(!item.Key || !item.Key.isActiveAndEnabled)removeCoins.Add(item.Key);
            foreach(var c in removeCoins)drops.Remove(c);
        }
    }
    void ClearCombat()
    {
        turns.Clear();mobs.Clear();moving.Clear();actors.Clear();drops.Clear();claimed.Clear();removeCoins.Clear();
        scan=0;offset=nextMob=0;fromRemote=false;
    }
}
