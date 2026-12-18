import java.io.*;
import com.ptc.pfc.pfcAsyncConnection.*;
import com.ptc.pfc.pfcModel.*;
import com.ptc.pfc.pfcModelItem.*;
import com.ptc.pfc.pfcDimension.*;
import com.ptc.pfc.pfcSolid.*;
import com.ptc.pfc.pfcFeature.*;
import com.ptc.pfc.pfcSession.*;
import com.ptc.pfc.pfcBase.*;

public final class Inspect {
  static PrintWriter out;
  static void report(Solid m, String stage) throws Throwable {
    out.print(stage); out.print(" "); out.println(m.GetFullName());
    Features failed = m.ListFailedFeatures();
    out.print("failed "); out.println(failed==null ? 0 : failed.getarraysize());
    out.print("rel "); out.println(m.GetRelativeAccuracy());
    out.print("abs "); out.println(m.GetAbsoluteAccuracy());
    ModelItems fs = m.ListItems(ModelItemType.ITEM_FEATURE);
    out.print("features "); out.println(fs==null ? 0 : fs.getarraysize());
    ModelItems ds = m.ListItems(ModelItemType.ITEM_DIMENSION);
    out.print("dims "); out.println(ds==null ? 0 : ds.getarraysize());
    if(ds!=null) for(int i=0; i<ds.getarraysize(); i++){
      BaseDimension d=(BaseDimension)ds.get(i);
      out.print("dim "); out.print(d.GetId()); out.print(" "); out.print(d.GetSymbol());
      out.print(" "); out.println(d.GetValue().GetDoubleValue());
    }
    MassProperty p=m.GetMassProperty(null);
    out.print("volume "); out.println(p.GetVolume());
    out.print("area "); out.println(p.GetSurfaceArea());
    out.print("density "); out.println(p.GetDensity());
    out.print("mass "); out.println(p.GetMass());
    Point3D center=p.GetGravityCenter();
    for(int k=0;k<3;k++){out.print("center "); out.println(center.get(k));}
    out.println("END");
  }
  public static void main(String[] args) throws Throwable {
    AsyncConnection ac=null;
    try{
      out = new PrintWriter(new FileWriter("results.txt"),true);
      System.loadLibrary("pfcasyncmt");
      ac=pfcAsyncConnection.AsyncConnection_Start(args[0],null);
      Session s=ac.GetSession();
      BufferedReader in=new BufferedReader(new FileReader("models.txt"));
      String name;
      while((name=in.readLine())!=null){
        int dot = name.indexOf('.');
        ModelDescriptor md = pfcModel.ModelDescriptor_Create(name.endsWith(".asm") ? ModelType.MDL_ASSEMBLY : ModelType.MDL_PART,name.substring(0,dot),"");
        Solid m=(Solid)s.RetrieveModel(md);
        report(m,"loaded");
        m.Regenerate(null);
        report(m,"regenerated");
        if(new File("vary-samples").exists() && (name.equals("ncmdl_bar.prt") || name.equals("ncmdl_billet.prt"))){
          boolean bar=name.equals("ncmdl_bar.prt");
          Parameter d=m.GetParam(bar ? "WP_D" : "WP_X");
          double old=d.GetValue().GetDoubleValue();
          if(old!=(bar ? 6.0 : 2.0)) throw new Exception("Unexpected sample value");
          d.SetValue(pfcModelItem.CreateDoubleParamValue(bar ? 8.0 : 2.5));
          m.Regenerate(null);
          report(m,"changed");
          d.SetValue(pfcModelItem.CreateDoubleParamValue(old));
          m.Regenerate(null);
          report(m,"restored");
        }
        if(new File("write-versions").exists())m.Save();
      }
      in.close();
      out.println("PASS");
    }catch(Throwable x){ if(out!=null)x.printStackTrace(out); throw x; }
    finally { if(out!=null)out.close(); if(ac!=null)ac.End(); }
    System.exit(0);
  }
  public static void stop(){}
}
