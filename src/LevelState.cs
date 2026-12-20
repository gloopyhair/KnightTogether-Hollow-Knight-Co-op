using System;
using System.IO;
using System.Collections.Generic;
namespace KnightTogether;
public partial class CoopPlugin
{
    // Copy only the game's persistent room records. Never deserialize a save
    // file from the network and never change the guest's save on disk.

    void WriteLevel(BinaryWriter w,string scene)
    {
        var db=SceneData.instance;
        w.Write(scene);
        foreach(var x in db.persistentBoolItems){
            if(x==null || (scene!="" && x.sceneName!=scene))continue;
            w.Write((byte)1);w.Write(x.sceneName??"");w.Write(x.id??"");w.Write(x.activated);w.Write(x.semiPersistent);
        }
        foreach(var x in db.persistentIntItems){
            if(x==null || (scene!="" && x.sceneName!=scene))continue;
            w.Write((byte)2);w.Write(x.sceneName??"");w.Write(x.id??"");w.Write(x.value);w.Write(x.semiPersistent);
        }
        foreach(var x in db.geoRocks){
            if(x==null || (scene!="" && x.sceneName!=scene))continue;
            w.Write((byte)3);w.Write(x.sceneName??"");w.Write(x.id??"");w.Write(x.hitsLeft);
        }
        w.Write((byte)0);
    }
    void ReadLevel(BinaryReader r,bool seed)
    {
        string area=Name(r);Check(seed==(area==""));
        var flags=new List<PersistentBoolData>();
        var numbers=new List<PersistentIntData>();
        var rocks=new List<GeoRockData>();
        for(int n=0;;n++){
            int kind=r.ReadByte();if(kind==0)break;
            Check(n<60000);string room=Name(r),id=Name(r);Check(seed || room==area);
            switch(kind){
                case 1:flags.Add(new PersistentBoolData{sceneName=room,id=id,activated=r.ReadBoolean(),semiPersistent=r.ReadBoolean()});break;
                case 2:numbers.Add(new PersistentIntData{sceneName=room,id=id,value=r.ReadInt32(),semiPersistent=r.ReadBoolean()});break;
                case 3:rocks.Add(new GeoRockData{sceneName=room,id=id,hitsLeft=r.ReadInt32()});break;
                default:Check(false);break;
            }
        }
        var db=SceneData.instance;
        db.persistentBoolItems.RemoveAll(x=>seed || x.sceneName==area);
        db.persistentIntItems.RemoveAll(x=>seed || x.sceneName==area);
        db.geoRocks.RemoveAll(x=>seed || x.sceneName==area);
        db.persistentBoolItems.AddRange(flags);db.persistentIntItems.AddRange(numbers);db.geoRocks.AddRange(rocks);
    }
    static void LevelSaved()
    {
        if(self==null || !self.live || !self.host || self.wiping || !Play || Movie)return;
        string room=GameManager.GetBaseSceneName(Scene);
        if(!string.IsNullOrEmpty(room))self.Say(Msg.Level,w=>self.WriteLevel(w,room));
    }
    static void Entrance(GameManager __instance)
    {
        if(self==null || !self.live || !self.travelling || self.wiping || __instance.RespawningHero || self.direct)return;
        string door=__instance.entryGateName;
        TransitionPoint first=null;
        foreach(var t in TransitionPoint.TransitionPoints){
            if(!t || t.gameObject.scene.name!=self.target)continue;
            if(t.name==door)return;
            if(!first)first=t;
        }
        if(first)__instance.entryGateName=first.name;
    }
}
