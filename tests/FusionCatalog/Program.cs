using Terraria;
Console.WriteLine();
Terraria.Program.SavePath="/tmp";
Main.dedServ=true; Main.netMode=2;
Main.rand=new Terraria.Utilities.UnifiedRandom(52);
Main.GameMode=2;
var p=new Player{whoAmI=0}; Main.player[0]=p;

for(int i=1;i<Terraria.ID.ItemID.Count;i++){
try{
if(i==5100)continue;var it=new Item();it.SetDefaults(i);
if(it.vanity||(!it.accessory&&it.headSlot<0&&it.bodySlot<0&&it.legSlot<0))continue;
p.ResetEffects(); p.lifeRegen=0;
p.GrantArmorBenefits(it);
if(it.accessory&&it.wingSlot<=0&&i!=5100)p.ApplyEquipFunctional(3,it);
Show($"I {i}");
}catch(Exception e){Console.WriteLine($"ERR {i} {e}");}}
void Show(string key){
var values=new[]{p.statDefense,p.endurance*100,p.lifeRegen,(p.meleeDamage-1)*100,(p.rangedDamage-1)*100,(p.magicDamage-1)*100,(p.minionDamage-1)*100,p.meleeCrit-4,p.rangedCrit-4,p.magicCrit-4}.Select(x=>(int)Math.Round(x)).ToArray();
if(values.Any(x=>x!=0))Console.WriteLine(key+" "+string.Join(" ",values));}
for(int i=1;i<Terraria.ID.PrefixID.Count;i++){
p.ResetEffects();p.lifeRegen=0;p.GrantPrefixBenefits(new Item{prefix=(byte)i});Show($"P {i}");}
Terraria.DataStructures.ArmorSetBonuses.Initialize();
foreach(var s in Terraria.DataStructures.ArmorSetBonuses.All){
p.ResetEffects();p.lifeRegen=0;if(s.Effect.Method.Name is "Stardust" or "Forbidden")continue;s.Effect(p);Show($"S {s.Head} {s.Body} {s.Legs}");}
