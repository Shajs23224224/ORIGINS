using System;
using System.Linq;
using Origins.Application;
using Origins.Core;
using Terraria;
using Terraria.ID;
using TerrariaApi.Server;
using TShockAPI;

namespace Origins.Integration;

internal static class FusionSlots
{
    internal static int Index(string s) => int.TryParse(s,out int v) && v is >=1 and <=7 ? v+2 : -1;
}
public sealed partial class OriginsPlugin
{
 private void FusionFor(TSPlayer p,string[] c){
  if(!p.RealPlayer || !p.HasPermission("origins.skill")) {
   p.SendErrorMessage("Requiere un jugador con permiso origins.skill."); return;
  }
  if(!_worldReady || _core?.Config?.Mode!="active") {
   p.SendErrorMessage("ORIGINS debe estar en modo active y el mundo cargado."); return;
  }
  if(c.Length>0) c[0]=c[0].ToLowerInvariant();
  if(!CanDamage(p)){
   p.SendErrorMessage("Requiere SSC activo, iniciar sesión, personaje vivo y cuenta sin bloqueo.");return;
  }
  var view=ProgressView(p);
  if(view?.Saved is not { } profile || !AlienFusion.Enabled(profile.State)){
   p.SendErrorMessage("Requiere Hacker nivel 10 o Alien nivel 100.");return;
  }
  var token=view.Value.Session;
  if(c.Length>0&&c[0]=="arrastre"){MaskCommand(p,token,c);return;}
  var gear=Gear(token,profile.State);
  var t=p.TPlayer;
  if(c.Length==0||c[0]=="ver"){
   foreach(int i in Enumerable.Range(3,7).Where(i=>t.IsItemSlotUnlockedAndUsable(i))){
    var item=t.armor[i];
    p.SendInfoMessage($"{i-2} - "+(item.IsAir?"Libre":$"{item.Name} (ID {item.type}, prefijo {item.prefix}, defensa propia {item.defense})"));
   }
   p.SendInfoMessage($"Defensa nativa (servidor): {t.statDefense} | Protección virtual de vínculos {(gear.VirtualProtection?"ACTIVA":"DESACTIVADA")} | reserva automática {(gear.ReserveProtection?"ACTIVA":"DESACTIVADA")}.");
   p.SendInfoMessage("/fusion llenar 938 | /fusion equipar 2 5 | /fusion unir 1 2 | /fusion quitar 2 | /fusion arrastre");
   return;
  }
  if(p.HasPermission(Permissions.bypassssc)) p.SendWarningMessage("Tu cuenta omite el guardado SSC. El cambio puede perderse al reconectar.");
  if(t.CurrentLoadoutIndex is <0 or >2||t.chest!=-1||p.ItemInHand is {IsAir:false}){
   p.SendErrorMessage("Cierra el cofre y deja el cursor vacío antes de equipar.");return;
  }
  bool Slot(string s,out int index){
   index=FusionSlots.Index(s);return index>=3 && t.IsItemSlotUnlockedAndUsable(index);
  }
  void CancelMask(){
   _maskRearm.TryRemove(token,out _);
   if(_maskDrags.TryGetValue(token,out var active))lock(active)FinishMask(token,active,p);
  }
  bool NativeSlot(int i)=>t.IsItemSlotUnlockedAndUsable(i)&&t.armor[i].IsAir&&t.GetEffectiveArmor(i).IsAir&&
    !gear.Reserved(t.CurrentLoadoutIndex,i);
  if(c[0]=="llenar"){
   if(c.Length!=2||!int.TryParse(c[1],out int id)||id<=0||id>=ItemID.Count){
    p.SendErrorMessage("Usa /fusion llenar <ID del accesorio>.");return;
   }
   var available=Enumerable.Range(0,50).Where(i=>t.inventory[i].type==id&&Maskable(t.inventory[i])&&!t.inventory[i].favorited).ToArray();
   if(available.Length==0){p.SendErrorMessage("No hay copias físicas válidas, no favoritas, en el inventario.");return;}
   CancelMask();
   // A physical fill replaces virtual links for this item, never creates copies.
   int removed=gear.UnbindType(id);
   int equipped=0;
   foreach(int bag in available){
    int targetSlot=Enumerable.Range(3,7).FirstOrDefault(NativeSlot,-1);
    if(targetSlot<0)break;
    if(t.inventory[bag].type!=id||!Maskable(t.inventory[bag])||t.inventory[bag].favorited)continue;
    gear.UnbindBag(bag);
    MovePhysical(p,bag,targetSlot);
    equipped++;
   }
   gear.VirtualProtection=false;
   p.SendInfoMessage($"Fusión física: {equipped} copia(s) equipadas en el conjunto activo; {removed} vínculo(s) virtual(es) del ID {id} retirados. Protección virtual de vínculos desactivada; reserva automática independiente.");
   if(equipped==0)p.SendWarningMessage("Sin ranuras funcionales disponibles. Desbloquea o libera una; los objetos siguen en el inventario.");
   else p.SendSuccessMessage("Comprueba la defensa nativa en el inventario tras actualizarse y /fusion ver.");
   return;
  }
  bool add=c[0] is "unir" or "equipar";
  if((!add&&c[0]!="quitar")||c.Length!=(add?3:2)||!Slot(c[0]=="equipar"?c[1]:c[^1],out int dest)){
   p.SendErrorMessage("Usa /fusion equipar 2 5 (ranura, inventario), /fusion unir 1 2 o /fusion quitar 2.");return;
  }
  int inv;
  if(add){
   if(!NativeSlot(dest)){p.SendErrorMessage("El destino debe ser funcional, libre, no compartido y sin vínculo virtual.");return;}
   if(c[0]=="equipar"){
    if(!int.TryParse(c[2],out int cell)||cell is <1 or >50){p.SendErrorMessage("Inventario 1-50.");return;}
    inv=cell-1;
    if(!Maskable(t.inventory[inv])||t.inventory[inv].favorited){p.SendErrorMessage("Selecciona una copia real válida y no favorita.");return;}
   }else{
    if(!Slot(c[1],out int src)||src==dest||!Maskable(t.armor[src])){
     p.SendErrorMessage("Equipa primero una copia del accesorio en el origen.");return;
    }
    inv=Enumerable.Range(0,50).FirstOrDefault(i=>t.inventory[i].type==t.armor[src].type&&Maskable(t.inventory[i])&&!t.inventory[i].favorited,-1);
    if(inv<0){p.SendErrorMessage("Falta otra copia física válida y no favorita en el inventario.");return;}
   }
  }else{
   inv=Enumerable.Range(0,50).FirstOrDefault(i=>t.inventory[i].IsAir&&!gear.BagReserved(i),-1);
   if(inv<0||t.armor[dest].IsAir){p.SendErrorMessage("Revisa el espacio del inventario y la ranura.");return;}
  }
  CancelMask();
  if(add){
   gear.UnbindBag(inv);
   gear.VirtualProtection=false;
  }
  MovePhysical(p,inv,dest);
  p.SendSuccessMessage("Equipo físico actualizado. Comprueba /fusion ver y la defensa nativa en pantalla.");
 }
 private static void MovePhysical(TSPlayer p,int bag,int armorIndex)
 {
    var t=p.TPlayer;
    (t.inventory[bag],t.armor[armorIndex])=(t.armor[armorIndex],t.inventory[bag]);
    var inv=t.inventory[bag];var item=t.armor[armorIndex];
    p.PlayerData.StoreSlot(NetItem.InventoryIndex.Item1+bag,inv.type,inv.prefix,inv.stack,inv.favorited);
    p.PlayerData.StoreSlot(NetItem.ArmorIndex.Item1+armorIndex,item.type,item.prefix,item.stack,item.favorited);
    // Explicit private packet to the owner, including when the broadcast ignores
    // their own slot. No fake item IDs: both packets describe committed real state.
    p.SendRawData(AccessoryMaskProtocol.Slot((byte)p.Index,(short)(PlayerItemSlotID.Inventory0+bag),
        (short)inv.type,(short)inv.stack,inv.prefix,inv.favorited));
    MaskView(p,armorIndex,item);
    NetMessage.SendData(5,-1,p.Index,null,p.Index,PlayerItemSlotID.Inventory0+bag);
    NetMessage.SendData(5,-1,p.Index,null,p.Index,PlayerItemSlotID.Armor0+armorIndex);
 }
}
