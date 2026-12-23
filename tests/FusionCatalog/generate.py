from pathlib import Path
data=Path("results").read_text().splitlines()
assert not any(s.startswith("ERR") for s in data)
with open("../../src/Core/FusionCatalog.cs" if Path.cwd().name=="FusionCatalog" else "../src/Core/FusionCatalog.cs","w") as f:
 print("// Generated from TShock 6.2.1 by tests/FusionCatalog. Numeric combat deltas only.\nnamespace Origins.Core;\ninternal static class FusionCatalog\n{",file=f)
 for tag,method in zip('IPS',['Piece(int id)=>id','Prefix(int id)=>id','Set(int head,int body,int legs)=>(head,body,legs)']):
  print('    internal static FusionStats '+method+' switch\n    {',file=f)
  for s in data:
   if not s.startswith(tag+' '): continue
   x=s.split()[1:]
   key=x[0] if tag!='S' else '('+','.join(x[:2]+[x[2] if x[2]!='0' else '_'])+')'
   print('        '+key+'=>new('+','.join(x[-10:])+'),',file=f)
  print('        _=>default\n    };',file=f)
 print('}',file=f)
