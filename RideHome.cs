using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Diagnostics;
using System.Globalization;
using System.Xml.Serialization;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;

public class TimeOff {
 public DateTime Date;
 public int From,To;
 public bool Paid;
}
class Shift {
 public double Length,Absent,Deduct,Present,Credited,Finish;
 public bool OnLeave=false,Full,Off,WithPay;
 public static double Work(Options o,double from,double to){
  double lo=Math.Max(o.Start*60,from),hi=Math.Min(o.End*60,to);
  return Math.Max(0,hi-lo-(o.Pause?Math.Max(0,Math.Min(hi,o.Resume*60)-Math.Max(lo,o.Lunch*60)):0));
 }
 public Shift(Options o,DateTime day,double t,bool demo=false){
  Off=!demo&&((int)day.DayOfWeek+6)%7>=o.Week;
  Finish=o.End*60;Length=Work(o,0,Finish);
  double elapsed=Work(o,0,t);
  Credited=Present=Off?0:elapsed;
  if(Off||demo||o.ExceptionDay.Date!=day.Date||o.Status==0)return;
  Full=o.Status==1||o.Status==3;
  WithPay=o.Status==1;
  if(Full){Absent=Length;Present=0;if(!WithPay){Deduct=Length;Credited=0;}return;}
  Absent=Deduct=Math.Min(Length,Math.Max(0,o.Unpaid*60));
  double remaining=Length-Absent;
  if(o.Early){
   Finish-=Absent;
   if(o.Pause&&Finish<=o.Resume*60)Finish-=(o.Resume-o.Lunch)*60;
   Credited=Present=Math.Min(elapsed,remaining);
  }else{
   Credited=elapsed*remaining/Length;
   Present=Credited;
  }
  Full=remaining<=0;
 }
}
class Fest {
 public string Name; public DateTime Day;
 public Fest(string n,DateTime d){Name=n;Day=d.Date;}
 public string Label(DateTime now){int n=(Day-now.Date).Days;return n==0?"今天":n==1?"明天":n+" 天";}
 static DateTime Lunar(int y,int month,int day){
  var cal=new ChineseLunisolarCalendar();int leap=cal.GetLeapMonth(y);
  return cal.ToDateTime(y,month+(leap>0&&leap<=month?1:0),day,0,0,0,0);
 }
 static DateTime Qing(int year){
  // Apparent solar longitude reaches 15 degrees. Convert the instant to China Standard Time.
  var dt=new DateTime(year,4,4,12,0,0);double rad=Math.PI/180;
  for(int i=0;i<5;i++){
   double t=(dt-new DateTime(2000,1,1,12,0,0)).TotalDays/36525;
   double m=(357.52911+35999.05029*t-.0001537*t*t)*rad;
   double v=280.46646+36000.76983*t+.0003032*t*t+
    (1.914602-.004817*t-.000014*t*t)*Math.Sin(m)+(.019993-.000101*t)*Math.Sin(2*m)+.000289*Math.Sin(3*m)-.00569-.00478*Math.Sin((125.04-1934.136*t)*rad);
   dt=dt.AddDays(-(((v-15)%360+540)%360-180)/.9856);
  }
  return dt.AddHours(8).Date;
 }
 static DateTime dayKey,nyKey,sfKey;static bool fixedKey;static List<Fest> cache;
 public static List<Fest> Next(Options c,DateTime now){
  var d=now.Date;
  if(cache!=null&&dayKey==d&&nyKey==c.NewYear&&sfKey==c.Festival&&fixedKey==c.FixedHolidays)return cache;
  var all=new List<Fest>();
  for(int y=d.Year;y<=d.Year+2;y++){
   all.Add(new Fest("元旦",new DateTime(y,1,1)));
   if(y>=1901&&y<=2100){
    all.Add(new Fest("春节",Lunar(y,1,1)));all.Add(new Fest("端午",Lunar(y,5,5)));all.Add(new Fest("中秋",Lunar(y,8,15)));
   }
   all.Add(new Fest("清明",Qing(y)));all.Add(new Fest("五一",new DateTime(y,5,1)));all.Add(new Fest("国庆",new DateTime(y,10,1)));
  }
  all.RemoveAll(v=>v.Day<d);all.Sort((a,b)=>a.Day.CompareTo(b.Day));
  if(c.FixedHolidays){
   var ny=all.Find(v=>v.Name=="元旦");var sf=all.Find(v=>v.Name=="春节");
   if(c.NewYear.Date>=d)ny=new Fest("元旦",c.NewYear);
   if(c.Festival.Date>=d)sf=new Fest("春节",c.Festival);
   if(sf==null)sf=all.Find(v=>v.Name!="元旦");
   all=new List<Fest>{ny,sf};
  }else{
   var names=new HashSet<string>();all.RemoveAll(item=>!names.Add(item.Name));
  }
  cache=all;dayKey=d;nyKey=c.NewYear;sfKey=c.Festival;fixedKey=c.FixedHolidays;
  return cache;
 }
}

public class Options {
 public DateTime ExceptionDay=DateTime.MinValue;
 public int Status=0,Unpaid=120; public bool Early=false,FixedHolidays=false;
 public List<TimeOff> Leaves=new List<TimeOff>();
 public int IncomeSize=30,HolidaySize=26,ViewVersion=0; public bool Locked=false,Beach=false,AutoStories=true;
 public int Weather=0,Minutes=10; public bool Keep=true;
 public List<DateTime> Flowers=new List<DateTime>();
 public int Start=540, End=1080, Lunch=720,Resume=780, Week=5, Width=480, X=int.MinValue,Y;
 public bool Pause=true,Pin=true,Hide=false,Still=false,Monthly=false;
 public decimal Pay=400,Days=21.75m;
 public DateTime NewYear=new DateTime(2027,1,1),Festival=new DateTime(2027,2,6);
 public bool Valid(){return IncomeSize>=16&&IncomeSize<=40&&HolidaySize>=16&&HolidaySize<=40&&Weather>=0&&Weather<=3&&Minutes>=1&&Minutes<=1440&&Flowers!=null&&Start>=0&&End<1440&&End>Start&&(!Pause||(Start<Lunch&&Lunch<Resume&&Resume<End))&&Week>=5&&Week<=7&&Pay>=0&&Pay<=999999&&Days>=1&&Days<=31&&Width>=360&&Width<=1040&&NewYear.Year>=1901&&Festival.Year>=1901&&Festival.Year<=2100;}
 public Options Copy(){var copy=(Options)MemberwiseClone();copy.Leaves=new List<TimeOff>(Leaves);return copy;}
 public static DateTime Spring(int y){
  ChineseLunisolarCalendar c=new ChineseLunisolarCalendar();
  return c.ToDateTime(y,1,1,0,0,0,0);
 }
 public static string Left(DateTime target,DateTime d,bool spring){
  if(target.Date<d.Date){
   if(spring && target==Spring(target.Year) && d.Year<=2100){
    target=Spring(d.Year); if(target<d.Date&&d.Year<2100)target=Spring(d.Year+1);
   } else if(!spring&&target.Month==1&&target.Day==1)target=new DateTime(d.Year+1,1,1);
  }
  int n=(target.Date-d.Date).Days;return n==0?"今天":n<0?"已过":n+" 天";
 }
}
class Moment {
 public double progress,day,ride,arrival=-1;
 public bool onLeave,full,withPay,rest,waiting,done,off,demo;
 public string money,ny,sf,clock,first,second;
 public Moment(Options c,DateTime now,double play){
  demo=play>=0;
  double a=c.Start*60,b=c.End*60,l=c.Pause?c.Lunch*60:(a+b)/2,r=c.Pause?c.Resume*60:l;
  double t=now.TimeOfDay.TotalSeconds;
  if(demo){
   if(play<5)t=a+(l-a)*play/5;
   else if(play<7)t=l+(r-l)*(play-5)/2;
   else if(play<12)t=r+(b-r)*(play-7)/5;
   else t=b+play-12;
  }
  var plan=new Shift(c,now,t,demo);
  off=plan.Off;full=plan.Full;onLeave=plan.OnLeave;withPay=plan.WithPay;
  waiting=t<a;done=t>=plan.Finish;rest=t>=l&&t<r&&!done;
  progress=off||full?0:Math.Min(1,Math.Max(0,plan.Present/(plan.Length-plan.Absent)));
  day=Math.Min(1,Math.Max(0,(t-a)/(b-a)));
  if(done&&!off&&!full)arrival=t-plan.Finish;
  ride=off||full||waiting||rest||done||onLeave?0:1;
  clock=off||full||done?"00:00:00":TimeSpan.FromSeconds(Math.Ceiling(plan.Finish-t)).ToString(@"hh\:mm\:ss");
  decimal earned=(c.Monthly?c.Pay/c.Days:c.Pay)*(decimal)plan.Credited/(decimal)plan.Length;
  money=c.Hide?"••••":("¥"+earned.ToString("0.00",CultureInfo.InvariantCulture));
  var holidays=Fest.Next(c,now);first=holidays[0].Name;second=holidays[1].Name;
  ny=holidays[0].Label(now);sf=holidays[1].Label(now);
 }
}
class Scene {
 Graphics g;
 static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
 static Color Mix(Color a,Color b,double k){return Color.FromArgb((int)(a.R+(b.R-a.R)*k),(int)(a.G+(b.G-a.G)*k),(int)(a.B+(b.B-a.B)*k));}
 static double Cut(double q){return Math.Max(0,Math.Min(1,q));}
 static double Ease(double q){q=Cut(q);return q*q*(3-2*q);}
 static float Sin(double a){return (float)Math.Sin(a);}
 static float Cos(double a){return (float)Math.Cos(a);}
 Color ink=C("302f2a"),cream=C("fffdf4"),red=C("cf5036"),gold=C("ffca51");
 Pen P(Color c,float w){Pen p=new Pen(c,w);p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;return p;}
 PointF[] pts(float[] a){PointF[] b=new PointF[a.Length/2];for(int i=0;i<b.Length;i++)b[i]=new PointF(a[2*i],a[2*i+1]);return b;}
 void Line(Color c,float w,params float[] a){using(Pen p=P(c,w))g.DrawLines(p,pts(a));}
 void B(Color c,float w,params float[] a){using(Pen p=P(c,w))g.DrawBeziers(p,pts(a));}
 void Shape(Color c,float w,params float[] a){var q=pts(a);using(Brush b=new SolidBrush(c))g.FillPolygon(b,q);if(w>0)using(Pen p=P(ink,w))g.DrawPolygon(p,q);}
 void E(Color c,float x,float y,float rx,float ry,float w=0){
  if(c!=Color.Empty)using(Brush b=new SolidBrush(c))g.FillEllipse(b,x-rx,y-ry,rx*2,ry*2);
  if(w>0)using(Pen p=P(ink,w))g.DrawEllipse(p,x-rx,y-ry,rx*2,ry*2);
 }
 void Text(string s,string family,float size,Color col,float x,float y,bool bold=false,float max=600){
  using(Font f=new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(StringFormat sf=new StringFormat(){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
  using(Brush brush=new SolidBrush(col)){
    var st=g.Save();g.TranslateTransform(x,y);float scale=Math.Min(1,max/g.MeasureString(s,f).Width);g.ScaleTransform(scale,scale);
    g.DrawString(s,f,brush,new PointF(0,0),sf);g.Restore(st);
  }
 }
 void Heart(float x,float y,float k){
  var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(k,k);
  using(GraphicsPath p=new GraphicsPath()){
   p.AddBezier(0,10,-25,-6,-7,-17,0,-7);p.AddBezier(0,-7,9,-17,23,-4,0,10);
   using(Brush br=new SolidBrush(red))g.FillPath(br,p);
  }g.Restore(st);
 }
 static void Quad(GraphicsPath p,float x,float y,float a,float b,float u,float v){
  p.AddBezier(x,y,(x+2*a)/3,(y+2*b)/3,(2*a+u)/3,(2*b+v)/3,u,v);
 }
 static GraphicsPath Digit(string raw){
  var p=new GraphicsPath();float x=0,y=0;
  var tokens=System.Text.RegularExpressions.Regex.Matches(raw,"[A-Z]|-?[0-9]+");
  int j=0;Func<float> read=delegate{return float.Parse(tokens[j++].Value,CultureInfo.InvariantCulture);};
  while(j<tokens.Count){
   string op=tokens[j++].Value;float a=read(),b=read();
   if(op=="M"){p.StartFigure();x=a;y=b;continue;}
   if(op=="L"){p.AddLine(x,y,a,b);x=a;y=b;continue;}
   float u=read(),v=read();
   if(op=="Q"){Quad(p,x,y,a,b,u,v);x=u;y=v;continue;}
   float h=read(),k=read();p.AddBezier(x,y,a,b,u,v,h,k);x=h;y=k;
  }return p;
 }
 static readonly GraphicsPath[] digits=Array.ConvertAll(new string[]{"M1 -23 C-22 -26 -24 26 -1 23 C20 23 22 -22 1 -23","M-9 -13L2 -23L0 23M-10 23L11 23","M-15 -13C-8 -34 23 -22 12 -4Q7 5 -16 23L16 22","M-14 -17Q15 -32 14 -13Q13 -4 -2 -2C26 -4 17 33 -15 19","M11 23L12 -23L-17 10L18 9","M14 -22L-11 -21L-14 -1C18 -15 27 29 -13 21","M10 -23C-15 -18 -27 23 0 23C22 24 21 -10 0 -6Q-10 -5 -14 3","M-15 -22L16 -23L-5 23","M0 0C-29 -9 -8 -34 10 -20Q24 -6 0 0C-28 8 -11 32 10 20Q25 7 0 0","M-11 23C15 17 25 -23 0 -23C-21 -23 -21 9 0 6Q10 5 14 -3"},Digit);
 static readonly int[] xs={230,285,370,425,510,565};
 static readonly string ui="Microsoft YaHei UI";
 public static Color Paper=C("e5eff2");
 public Options opt=new Options();
 public int IncomeSize=30,HolidaySize=26,ViewVersion=0; public bool Locked=false,Beach=false,AutoStories=true;
 public int Weather { get{return opt.Weather;} }
 public double Hold=-1,Wind=-1,Force=.22,StoryTime=-1;
 public int Story=-1;
 double Charge {get{return Hold>=0?Cut(Hold/1.6):0;}}
 bool Active {get{return Hold>=0||Wind>=0;}}
 double Slide(double t,double a,double b){return Ease((t-a)/(b-a));}
 static readonly Color[] Skies={Paper,C("dce4e6"),C("cfdfeb"),C("d3e5ee")};
 static readonly Color[] petals={C("f59175"),C("fffdf5"),C("f4c664"),C("e1b3de"),C("ffaac1"),C("fcb067")};
 double sunsetTime=-1;
 public Color Sky { get{return Mix(Skies[Weather],C("aabed7"),Slide(sunsetTime,3.7,8));}}
 void Fill(Color shade,float weight,params float[] a){
  using(var p=new GraphicsPath()){
   p.AddBeziers(pts(a));p.CloseFigure();using(var br=new SolidBrush(shade))g.FillPath(br,p);
   if(weight>0)using(var pen=P(ink,weight))g.DrawPath(pen,p);
  }
 }
 void Cloud(float x,float y,float size,Color col,float border){
  if(size<=.01)return;
  var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size,size);
  Fill(col,border,-29,14,-50,14,-49,-13,-30,-12,-26,-31,-2,-33,5,-18,19,-30,34,-17,32,-5,54,-1,42,17,28,16);g.Restore(st);
 }
 public Color Background { get{return opt.Beach?Mix(C("fff1d6"),C("dedde1"),sunsetTime>=0?Slide(sunsetTime,4,8):Weather==2?.6:0):Sky;} }
 void Sea(double a){
  double evening=Slide(sunsetTime,3.8,8.4);
  Color tide=Mix(new[]{C("74cfd3"),C("89bdbf"),C("7ba9bf"),C("9acbd1")}[Weather],C("889fc1"),evening);
  Color top=Mix(new[]{C("ccebf4"),C("dce7e9"),C("c9dce7"),C("d5ecf3")}[Weather],C("c8d5e9"),evening);
  using(var b=new SolidBrush(top))g.FillRectangle(b,0,0,800,78);
  SkyDraw(a);
  Fill(Mix(tide,top,.53),0,0,65,72,35,119,74,207,73,287,72,326,67,369,74,461,84,623,46,800,60,800,69,800,73,800,78,512,77,228,78,0,78);
  using(var b=new SolidBrush(tide))g.FillRectangle(b,-1,72,802,30);
  Line(Mix(tide,cream,.6),1.7f,0,72,800,72);
  for(int layer=0;layer<3;layer++){
   var water=new List<PointF>();water.Add(new PointF(-2,91));
   for(int i=-2;i<=803;i+=3){
    float v=107-3*layer+2.7f*Sin(i*.040+a*1.9)+1.25f*Sin(i*.107-a*.85)+1.45f*Sin(a*2.7+i*.022)+.48f*Sin(i*.37+a);
    water.Add(new PointF(i,v));
   }
   water.Add(new PointF(803,91));
   using(var brush=new SolidBrush(layer==0?cream:layer==1?Mix(tide,cream,.5):tide))g.FillPolygon(brush,water.ToArray());
  }
  for(int i=0;i<21;i++){
   float x=(i*71+8)%800+5*Sin(a*1.3+i),y=77+i*13%22+.9f*Cos(a*2+i);
   Line(Color.FromArgb(155,255,255,244),1.6f,x,y,x+8+5*Sin(a*2.2+i),y);
  }
  var st=g.Save();g.TranslateTransform((Story==0?447:222)+21*Sin(a*.25),79+1.5f*Sin(a*2));g.RotateTransform(3*Sin(a*1.85));
  Line(ink,1.8f,0,-36,0,-4);Shape(cream,1.65f,-3,-33,-3,-9,-22,-9);Shape(C("ffae7c"),1.7f,3,-27,15,-9,3,-9);
  Shape(C("d76a52"),1.8f,-23,-5,21,-5,14,2,-15,2);Line(cream,2,-21,3,18,3);g.Restore(st);
  for(int j=0;j<3;j++){
   float x=303+12*Sin(a*.22)+j*24,y=18+3*Sin(j*8+a)+j%2*7,h=5+3*Sin(4*a+j);
   B(ink,1.7f,x-8,y-h,x-4,y-h,x-2,y-2,x,y,x+3,y-3,x+5,y-h,x+8,y-h);
  }
 }
 void Palm(double a){
  var palmState=g.Save();g.TranslateTransform(24,0);B(ink,11,102,121,106,101,107,77,91,55);B(C("dd9a61"),6.7f,102,121,106,101,107,77,91,55);
  for(int i=0;i<4;i++)Line(ink,1.5f,101-i*.3f,112-i*11,106-i*.3f,113-i*11);
  var st=g.Save();g.TranslateTransform(91,55);g.RotateTransform(3.5f*Sin(a*1.7));
  Fill(C("5bad83"),2.2f,0,1,-6,-39,25,-40,34,-36,20,-27,9,-19,0,1);
  Fill(C("74bf8d"),2.2f,0,0,-9,-35,-39,-24,-45,-12,-25,-15,-16,-5,0,0);
  Fill(C("84c995"),2.2f,0,0,10,-26,45,-21,52,0,35,-9,20,-3,0,0);
  Fill(C("62b382"),2.3f,0,0,-20,-14,-46,3,-41,28,-33,16,-13,14,0,0);
  Fill(C("70ba82"),2.2f,0,0,20,-8,39,14,32,33,25,22,3,15,0,0);
  E(C("b47747"),-5,4,5.4f,6,1.8f);E(C("d3935b"),5,5,5,5,1.8f);g.Restore(st);g.Restore(palmState);
  for(int j=0;j<22;j++)E(C("daaf78"),(j*91+29)%795,115+j*13%23,1.4f,.8f);
  st=g.Save();g.TranslateTransform(48+10*Sin(a*1.5),129);
  foreach(int d in new[]{-1,1}){
   float h=-6-3*Sin(a*4+d);Line(ink,1.55f,d*6,0,d*12,h);E(C("ff8569"),12*d,h,3.1f,3.2f,1.3f);
   Line(ink,1.4f,d*5,2,d*9,4,d*11,8);Line(ink,1.4f,d*5,1,d*11,1,d*14,4);
  }
  E(C("f17c5e"),0,0,8.4f,5.7f,1.7f);
  E(ink,-3,-1,1.05f,1.4f);E(ink,3,-1,1.05f,1.4f);g.Restore(st);
  E(cream,724,115,11,11,1.8f);E(Background,724,115,5.4f,5.4f,1.35f);
  foreach(int j in new[]{-1,1}){Line(red,3.6f,724+7*j,115,724+9.5f*j,115);Line(red,3.6f,724,115+7*j,724,115+9.5f*j);}
 }
 void BeachButton(){
  var st=g.Save();g.TranslateTransform(42,42);E(cream,0,0,24.3f,24.3f);
  if(!opt.Beach){
   E(C("ffbe64"),2,-6,6,6);
   for(int i=0;i<=7;i+=7)B(C("316b76"),2.4f,-14,i,-9,i+6,-5,i-5,0,i,5,i+5,9,i-5,14,i);
  }else{
   Fill(C("96c19e"),2,0,-15,-5,-15,-24,9,-2,9,20,10,6,-14,0,-15);Line(ink,2.2f,0,1,0,15);
  }g.Restore(st);
 }


 void SkyDraw(double a){
  int w=Weather;
  if(w==0&&sunsetTime<0)E(C("f8bb72"),535,68+1.6f*Sin(.75*a),27,27);
  if(w>0){
   for(int i=0;i<4;i++)Cloud(new[]{60,207,496,719}[i]+23*Sin(a*.28+i*2),new[]{30,55,35,25}[i],new[]{.7f,1.1f,.95f,.84f}[i],w==2?C(i%2==0?"b6cbd5":"a6bccc"):C(i%2==0?"eef3f4":"f9fbfa"),0);
  }
  if(w>=2)for(int i=1;i<=67;i++){
   float p=(float)((i*.617+a*(w==2?1.38:.26)*(1+i%5*.1))%1);
   float x=4+i*139%810+(w==2?-20*p:7*Sin(i+3*a)),y=p*118;
   if(w==2)Line(Color.FromArgb(160,102,142,170),1.45f,x,y,x-2,y+8);
   else E(Color.White,x,y,1.5f+i%3*.6f,1.5f+i%3*.6f);
  }
  if(sunsetTime>=0){
   float m=(float)Slide(sunsetTime,4.4,7.4);
   if(m>.01f){
    E(cream,285,52,17*m,17*m);E(Sky,292,47,15*m,15*m);
    for(int j=0;j<5;j++){float x=new[]{205,332,395,459,720}[j],y=new[]{71,42,89,33,52}[j],k=m*(3+Sin(3*a+j));Line(cream,1.8f,x-k,y,x+k,y);Line(cream,1.8f,x,y-k*1.5f,x,y+k*1.5f);}
   }
  }
 }
 void Details(double a){
  if(Weather==0){
   var st=g.Save();g.TranslateTransform(164+17*Sin(a*1.68),81+9*Sin(a*2.3)+3*Cos(4*a));g.RotateTransform(24*Sin(3*a));
   g.ScaleTransform(.22f+.77f*Math.Abs(Sin(12*a)),.82f);
   Fill(C("ffb968"),1.45f,0,1,-16,-15,-12,4,-6,3,-8,10,-2,7,0,4,6,10,12,3,6,2,12,-4,9,-10,0,1);Line(ink,1.75f,0,-2,0,5);g.Restore(st);
  }else if(Weather==1){
   for(int j=0;j<4;j++){
    float p=(float)((a*.14+.238*j)%1);var st=g.Save();g.TranslateTransform(123+163*p,53+61*p+11*Sin(p*12+j));g.RotateTransform(p*260+j*20);float k=Math.Max(.01f,.86f*Math.Min(1,4*Sin(p*Math.PI)));g.ScaleTransform(k,k);
    E(j%2==0?C("eeb467"):C("95b480"),0,0,7,3.8f,1.35f);Line(ink,1.3f,-10,0,2,0);g.Restore(st);
   }
  }else if(Weather==2){
   foreach(int x in new[]{132,342,564}){E(C("a7c8d9"),x,125,38,3);Line(cream,1.3f,x-16,125,x-3,125);}
   for(int j=0;j<3;j++){float p=(float)((a*1.2+j*.3)%1);E(C("5788aa"),new[]{620,707,123}[j],(j==2?100:84)+(j==2?22:38)*p*p,1.4f,2.5f);}
   Shape(cream,1.7f,70,121,77,109,88,109,90,121);
   Fill(C("dc7962"),2.1f,63,111,67,90,93,93,99,111);E(cream,78,102,2.4f,2.4f);E(cream,90,106,2,2);
  }else{
   Line(Color.White,5,619,80,663,39,707,79);Line(Color.White,5,94,124,141,124);Line(Color.White,5,542,121,591,121);
   B(Color.White,5,94,70,105,45,117,45,128,70);
   E(cream,61,110,12,12,2);E(cream,61,93,9,9,2);E(ink,58,92,1,1);Shape(C("f2a257"),1,62,93,74,95,62,96);Line(red,4,53,101,69,101,73,108);
   E(ink,60,109,1.3f,1.3f);E(ink,60,115,1.3f,1.3f);Shape(C("688393"),1.6f,52,86,55,79,64,78,68,87);
  }
 }
 void Dress(double a,float bob,bool riding){
  int w=Weather;
  if(w==2){
   if(riding)for(int j=0;j<7;j++){
    float p=(float)((j*.28+a*2.35)%1),dx=(j%2==0?-23:24)-p*(17+j*2);
    E(Color.FromArgb((int)(235*Sin(Math.PI*p)),110,157,187),dx,120-(8+j%3*4)*4*p*(1-p),1.7f,3.3f);
   }
   g.TranslateTransform(0,bob*.72f);float hem=Story==0?-18:-27,h=78+2.15f*Sin(a*6.8);
   Fill(C("ffd054"),2.4f,-7,49,-14,55,-18,67,hem,h,-10,85,11,80,14,79,14,66,4,51,-7,49);
   B(cream,2.9f,hem+5,h-4,-7,79,3,76,11,75);
   Shape(C("ffce49"),2,-3,59,12,73,18,71,6,54);
   E(ink,-3,62,1.3f,1.3f);E(ink,-4,69,1.3f,1.3f);
   Fill(C("ffcc42"),2.3f,-12,51,-13,27,3,21,12,31,25,47,12,61,-12,51);
   E(cream,7.5f,44,8.2f,8.8f,2);Shape(C("ffe58a"),2,-1,38,10,35,23,39,21,41,-1,41);Line(cream,2,-9,43,-7,36,-4,33);E(ink,11,44,1.3f,1.3f);
  }else{
   Color jacket=w==0?C("f3c65e"):w==1?C("73ae9b"):C("86bddd");
   using(var p=new GraphicsPath()){
    Quad(p,-17,77+bob*.4f,-10,47+bob,4,54+bob);
    p.AddLines(pts(new float[]{4,54+bob,17,72,10,75,1,66+bob,-5,82+bob*.4f}));p.CloseFigure();
    using(Brush br=new SolidBrush(jacket))g.FillPath(br,p);
    using(Pen pen=P(ink,2.4f))g.DrawPath(pen,p);
   }
   g.TranslateTransform(0,bob);E(cream,5,44,10,10,2.4f);
   if(w==3){
    Shape(jacket,2,-19,76,-14,57,-4,51,8,57,18,69,13,76,4,68,-1,81,-14,80);
    Line(C("517886"),1.6f,-14,66,-1,69);Line(C("517886"),1.6f,-16,72,-4,75);Line(red,6,-8,54,7,55);
    Fill(C("dc604b"),2.2f,-7,42,-9,24,15,21,17,39);Shape(cream,2,-8,40,9,36,18,37,18,43,7,42,-8,46);E(cream,2,26.5f,4.4f,4.4f,2);E(ink,11,46,1.2f,1.2f);
   }else{
    using(GraphicsPath p=new GraphicsPath()){
     Quad(p,-6,47,-8,30,9,33);p.AddLine(9,33,21,40);p.AddLine(21,40,4,40);p.AddLine(4,40,1,48);p.CloseFigure();
     using(Brush b=new SolidBrush(w==1?C("40596c"):ink))g.FillPath(b,p);using(Pen pen=P(ink,2.4f))g.DrawPath(pen,p);
    }
   }
   float f=riding?1:.3f;
   B(w==1?C("da8845"):C("e15e42"),w==3?7:5,-7,57,-16,50+Sin(a*6)*3*f,-23,53+4*Sin(a*6+1)*f,Story==0?-23:-32,(Story==0?48:61)+(1-f)*11+Sin(a*6+2)*4*f);
  }
 }
 public void WindButton(double a){
  var st=g.Save();g.TranslateTransform(757,42);g.ScaleTransform(1.25f,1.25f);g.TranslateTransform(-20,-20);
  Color c=C("3e584d");E(cream,20,20,19.4f,19.4f);
  Line(c,2,9,15.5f,18,15.5f);B(c,2,18,15.5f,25,15,21,5,16.6f,11.5f);
  Line(c,2,7.5f,20,27.5f,20);B(c,2,27.5f,20,35,20,32,8,25,14.7f);
  Line(c,2,11,24.5f,16,24.5f);B(c,2,16,24.5f,22,25,17,34,14.3f,28);
  Fill(C("a1c6a0"),1.6f,22.8f,29,21.8f,22.8f,28,22,31.5f,23,31,31,24,31,22.8f,29);Line(c,1.4f,21.5f,31.6f,26.8f,26.5f);
  if(Hold>0)using(var p=P(C("dd7446"),2.6f))g.DrawArc(p,1.8f,1.8f,36.4f,36.4f,-90,(float)Charge*360);
  g.Restore(st);
 }
 public float WindEffect(float x,double a){
  if(!Active)return x;
  double t=Hold>=0?Hold:Wind,u=Hold>=0?Charge:Force;
  float gather=(float)(Hold>=0?Ease(t/.29):Ease(t/.28)-Slide(t,.32,.7));
  float push=(float)(Slide(Wind,.36,.99)-Slide(Wind,1.4,3.82));
  float room=Math.Min((float)(85+64*u),586-x);
  x=x-12*gather+room*push;
  if(Wind<.72){
   float z=(float)((.69+u*.62)*Ease(t/.22)*(1-Slide(Wind,.34,.7)));
   if(z>.01){
    var st=g.Save();g.TranslateTransform(x-94+2*(float)u*Sin(t*57),57+3*Sin(t*12));g.RotateTransform(6*(float)u*Sin(t*31));g.ScaleTransform(z,z);
    Cloud(0,0,1,Mix(C("9eabb5"),C("64677f"),u),2.5f);
    Line(ink,2.7f,-15,-6,-5,-1);Line(ink,2.7f,15,-6,5,-1);B(ink,2.7f,-5,10,-2,6,2,6,5,10);
    E(ink,-9,2,2.25f,2.25f);E(ink,9,2,2.25f,2.25f);
    Line(C("ffaf87"),3,-21,5,-17,6);Line(C("ffaf87"),3,17,6,21,5);
    if(u>.75)Shape(gold,1.6f,-33,-11,-43,-23,-39,-22,-44,-33,-29,-22,-35,-23);
    g.Restore(st);
   }
  }
  if(Wind>.34&&Wind<2.12){
   double p=(Wind-.34)/1.78;Color wind=Color.FromArgb((int)(250*Ease(p/.15)*(1-Slide(p,.52,1))),cream);
   B(wind,4,x-192,55,x-136,34,x-131,72,x-73,58);Line(wind,4,x-181,69,x-52,67);B(wind,4,x-162,80,x-105,79,x-85,81,x-98,89);
   for(int i=0;i<8+u*14;i++){
    double v=Cut((t-.37-.042*(i%6))/1.39),r=i*2.4;
    float px=x-100-room*push+(float)(v*(Sin(r)*(86+47*u)+49))+20*Sin(v*6+r)*Sin(v*Math.PI);
    float py=(float)(51+64*v+Sin(v*Math.PI)*(Sin(r*3)*39-25));
    float z=Sin(v*Math.PI)*(.66f+.28f*Cos(r));
    if(z>.03){var st=g.Save();g.TranslateTransform(px,py);g.RotateTransform((float)v*360+i*23);E(i%3==0?C("98bca4"):petals[i%6],0,0,7*z,4*z,1);g.Restore(st);}
   }
  }
  return x;
 }
 void Flowers(double t){
  DateTime now=DateTime.Now;
  int count=opt.Flowers.FindAll(d=>opt.Keep?d.Date==now.Date:(now-d).TotalMinutes<opt.Minutes).Count;
  if(count==0)return;
  int rows=(int)Math.Ceiling(Math.Sqrt(count/25.0)),cols=Math.Max(25,(int)Math.Ceiling(count/(double)rows)),index=0,j=-1;
  double z=Math.Min(.86,Math.Min(1.26/rows,23.0/cols));
  foreach(var stamp in opt.Flowers){
   j++;double age=(now-stamp).TotalSeconds;
   if(opt.Keep?stamp.Date!=now.Date:age>=opt.Minutes*60)continue;
   int row=index/cols,col=index%cols;index++;
   if(cols==25)col=(col*9+8)%25;
   float x=143+467f*(col+.5f)/cols,y=rows==1?140+1.5f*Sin(col*7):119+25f*(row+1)/rows;
   float grow=(float)(z*Ease(age/.38)*(opt.Keep?1:Ease((opt.Minutes*60-age)/1.2)));
   if(grow<=.001)continue;
   var st=g.Save();g.TranslateTransform(x,y);g.RotateTransform(4*Sin(t*1.7+col));g.ScaleTransform(grow,grow);
   Line(C("698f70"),2.4f,0,0,0,-15);Line(C("698f70"),2,0,-4,-5,-8);
   for(int i=0;i<5;i++)E(petals[j%6],4.8f*Sin(i*1.257),-15-4.8f*Cos(i*1.257),3.7f,3.7f,1.1f);
   E(gold,0,-15,3,3,1.1f);g.Restore(st);
  }
 }

 void Tales(float x,double a){
  double t=StoryTime;
  if(Story==0){
   double u=Cut((t-3.59)/.86),arc=4*u*(1-u);
   float xx=(float)((133+66*Slide(t,1.2,3.7))*(1-u)+(x-43)*u);
   float yy=(float)(120-42*u-arc*37);
   bool run=t>1.2&&t<3.7;
   var st=g.Save();g.TranslateTransform(xx,yy-(run?2*(1+Sin(t*17)):0));
   Color fur=C("f5a456");
   float tail=-16+Sin(t*4)*5;
   B(ink,8,-7,-7,-23,-3,-21,-23,-26,tail);B(fur,4,-7,-7,-23,-3,-21,-23,-26,tail);
   E(fur,0,-10,run?15:10,10,2);
   for(int j=-1;j<=1;j+=2){float q=j*(run?10+5*Sin(17*t):6);Line(ink,6,6*j,-8,q,-2);Line(cream,2.4f,6*j,-8,q,-2);}
   g.TranslateTransform(run?10:3,run?-17:t>7?-18:-23);
   E(fur,0,0,12,9,2);
   Shape(fur,1.8f,-11,-2,-10,-12,-4,-7);Shape(fur,1.8f,4,-7,11,-12,11,-2);
   Line(C("af532e"),1.6f,-2,-7,-1,-3);Line(C("af532e"),1.6f,2,-6,2,-4);
   E(cream,3,4,6,3);E(ink,3,2,1,1);
   foreach(int i in new[]{-2,7})if(t<7)E(ink,i,0,1.3f,1.7f);else Line(ink,1.6f,i-1,-1,i,1,i+2,-1);
   Line(ink,1.4f,-8,2,-16,0);Line(ink,1.4f,9,1,15,-1);
   g.Restore(st);
   if(t>5.13&&t<6.86)Heart(x-51,39-(float)(t-5.13)*13,.77f*Sin((t-5.13)*1.81));
  }else if(Story==1){
   for(int i=0;i<2;i++){
    double a1=Cut((t-.76-.46*i)/2.02),a2=Cut((t-7.08+.5*i)/1.94),q=a1-a2;
    if(q<=0)continue;
    float z=(float)Math.Min(Ease(a1*5),Ease((1-a2)*5)),bx=x+(i==1?28:3),by=i==1?62:Weather>1?19:24;
    float xx=(float)(328+(bx-328)*Ease(q)+(i==1?27:-20)*Sin(q*Math.PI));
    float yy=(float)((179+17*i-by)*(1-q)*(1-q)+by-33*q*(1-q));
    E(Color.Empty,328,179+i*17,3.7f,3.7f,1.35f);
    if(z<.015f)continue;
    var st=g.Save();g.TranslateTransform(xx,yy);g.ScaleTransform((i==0?t<5:t<3)?z:-z,z);
    E(ink,0,0,8.5f,6.7f);E(ink,5,-3,5.6f,5.6f);E(cream,6,-4,1.3f,1.3f);
    Shape(ink,0,-6,0,-13,-5,-10,2,-13,5,-3,3);Shape(gold,.8f,9,-5,15,-3,9,0);
    Shape(C("53534c"),1,0,2,-8,1,-14,q<1?-5+9*Sin(t*39):-6,-5,-4);g.Restore(st);
   }
  }else if(Story==2){
   double r=Slide(t,1.05,2.52),up=Slide(t,1.68,3.08),d=Cut((t-3.08)/1.07),jump=Cut((t-6.98)/1.32);
   float sx=(float)(535-23*r+42*up),sy=(float)(68-15*r-38*up+52*d*d),radius=(float)(27-17*r-4*jump);
   if(d>0)sx=554+(x+31-554)*(float)(1-Math.Pow(1-d,3));
   if(jump>0){sx+=(664-sx)*(float)Ease(jump);sy=(float)(67+10*jump-188*jump*(1-jump));}
   if(jump<1){E(Color.FromArgb(60,255,223,100),sx,sy,radius+6,radius+6);E(C("f8bb72"),sx,sy,radius,radius);}
   Shape(C("dab075"),2,x+18,66,x+21,79,x+41,79,x+45,66);
   Line(C("95673d"),1.4f,x+21,72,x+41,72);Line(C("95673d"),1.4f,x+27,67,x+28,78);Line(C("95673d"),1.4f,x+36,67,x+35,78);
   if(t>8.3)Heart(663,22,.85f*(float)Ease((t-8.3)*2.2));
  }
 }

 void Rider(float x,double a,Moment m){
  var s=g.Save();g.TranslateTransform(x,0);
  bool riding=m.ride>0||Active||Story>=0;
  double coast=m.arrival<0?0:Ease(m.arrival/1.25);
  double spin=riding?a*4.5+Slide(Wind,.3,1.9)*(1+Force)*Math.PI*2:1.15;
  float bob=riding?1.15f*Sin(spin*2):.65f*Sin(a*2);
  for(int i=-23;i<25;i+=47){
   E(Color.Empty,i,103,18,18,2.4f);
   double ang=spin*1.85+coast*.95;
   B(C("73736c"),1.65f,i+18*Cos(ang),103+18*Sin(ang),i+18*Cos(ang+.1),103+18*Sin(ang+.1),i+18*Cos(ang+.21),103+18*Sin(ang+.21),i+18*Cos(ang+.3),103+18*Sin(ang+.3));
  }
  for(int i=0;i<2;i++){
   if(i==1){
    Line(red,3.5f,-23,103,-8,81,0,103,-23,103);
    Line(red,3.5f,0,103,16,80,-8,81);Line(red,3.5f,24,103,12,72,22,72);
   }
   double theta=spin+i*Math.PI;
   float px=7*Cos(theta),py=99+7*Sin(theta),dx=px+10,dy=py-78-bob*.4f;
   float dist=(float)Math.Sqrt(dx*dx+dy*dy),q=(float)Math.Sqrt(Math.Max(0,256-dist*dist/4))/dist;
   Line(ink,5.6f,-10,78+bob*.4f,(px-10)/2+dy*q,(py+78+bob*.4f)/2-dx*q,px,py,px+3,py);
  }
  if(Story==0){Line(ink,2.5f,-23,102,-37,79);Line(ink,2.5f,-56,79,-13,79);}
  if(Story==1)Line(red,3,20,72,30,72);
  Dress(a,bob,riding);
  if(m.rest&&!m.off&&!Active&&Story<0)Text("z Z",ui,12,ink,34,30+2*Sin(a*2),true);
  g.Restore(s);
 }
 public void Street(Graphics canvas,double a,Moment m){
  g=canvas;g.SmoothingMode=SmoothingMode.AntiAlias;
  double k=Ease(m.arrival/1.25);
  float x=183+385*(float)m.progress+17*(float)k;
  if(Story>=0){x=Story==0?267+(float)StoryTime*3.6f:Story==1?436+(float)StoryTime*1.6f:567+4*(float)Slide(StoryTime,0,7)+10*(float)Slide(StoryTime,7,8.1);k=Story==2?Slide(StoryTime,8.18,8.42):0;}
  if(opt.Beach)Sea(a);else SkyDraw(a);
  using(Pen pen=P(opt.Beach?C("9c784d"):ink,2.4f))using(GraphicsPath path=new GraphicsPath()){
   pen.DashPattern=new float[]{2.08f,2.92f};pen.DashCap=DashCap.Round;
   Quad(path,73,122,177,117,265,122);Quad(path,265,122,353,127,496,122);path.AddLine(496,122,728,122);
   g.DrawPath(pen,path);
  }
  double light=Slide(sunsetTime,8.18,8.42);
  if(light>0){
   E(Color.FromArgb((int)(48*light),255,202,72),664,86,55,48);
   E(Color.FromArgb((int)(80*light),255,219,109),664,88,43,35);
  }
  Shape(Mix(cream,C("ffe096"),light),2.4f,630,120,630,74,664,48,698,77,698,121);
  Shape(C("dd7457"),2.4f,619,82,663,40,708,81,703,88,663,53,625,88);
  Shape(Mix(C("f3c17a"),C("ffdf75"),k),2.4f,657,121,657,94,673,94,673,121);
  if(opt.Beach)Palm(a);else{
  Line(ink,2.4f,112,122,112,87);
  float sway=1.7f*Sin(a*1.55);
  using(GraphicsPath p=new GraphicsPath()){
   Quad(p,103,98,76,95,98+sway,63);Quad(p,98+sway,63,111+sway,36,123+sway,62);Quad(p,123+sway,62,148,100,119,99);
   using(Brush b=new SolidBrush(C("98bca4")))g.FillPath(b,p);
   using(Pen pen=P(ink,2.4f))g.DrawPath(pen,p);
  }
  Line(ink,2.4f,112,122,112,87);
  Details(a);}
  if(sunsetTime>=0){
   E(Mix(C("c2d4e0"),C("fff39c"),light),664,77,8,8,2);
   if(light>0){
    Line(Mix(ink,C("bc8738"),light),1.3f,656,77,672,77);
    Line(Mix(ink,C("bc8738"),light),1.3f,664,69,664,85);
   }
  }
  if(Active&&x>540)x-=(float)(80*(Ease((Wind>=0?Wind+.25:Hold)/.34)-Slide(Wind,1.4,3.78)));
  x=WindEffect(x,a);
  Rider(x,a,m);
  Flowers(a);
  if(Story<0&&!Active&&m.arrival>.22)Heart(663,23+2*Sin(a*2),.77f*(float)Ease((m.arrival-.2)/.5));
 }
 public void IconDraw(Graphics canvas){
  g=canvas;g.SmoothingMode=SmoothingMode.AntiAlias;E(Paper,64,64,63,63);
  g.TranslateTransform(62,-15);E(C("f8bb72"),29,53,18,18);
  Rider(0,1,new Moment(new Options(),DateTime.Today,4));
 }
 public void Paint(Graphics canvas,int width,Moment m,double a){
  sunsetTime=Story==2?StoryTime:m.arrival>=0?10:-1;
  if(m.arrival>=1.25&&Story<0&&!Active)a=10;
  g=canvas;g.ResetTransform();g.Clear(Background);g.ScaleTransform(width/800f,width/800f);
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  Street(canvas,a,m);
  WindButton(a);BeachButton();
  if((m.off||m.full)&&Story!=1)Text(m.full&&m.withPay?"带薪休假":"今天休息",ui,42,ink,400,189,true);
  else{
   string raw=(m.off||m.done)?"000000":m.clock.Replace(":","");
   for(int i=0;i<6;i++){
    var st=g.Save();g.TranslateTransform(xs[i],189);g.ScaleTransform(1.28f,1.28f);
    using(Pen p=P(ink,5))g.DrawPath(p,digits[raw[i]-48]);g.Restore(st);
   }
   foreach(int x in new[]{328,468})for(int j=0;j<2;j++){
    if(x==328&&Story==1&&StoryTime>.76+.46*j&&StoryTime<9.02-.5*j)continue;
    Line(ink,8,x,179+17*j,x,180+17*j);
   }
  }
  if(Story>=0)Tales(Story==0?267+(float)StoryTime*3.6f:Story==1?436+(float)StoryTime*1.6f:567+4*(float)Slide(StoryTime,0,7)+10*(float)Slide(StoryTime,7,8.1),a);
  if((m.waiting||m.rest||m.onLeave)&&!m.off&&!m.full&&Story<0)Text(m.onLeave?(m.withPay?"带薪假":"无薪假"):m.waiting?"未上班":"午休",ui,16,C("526f72"),400,239);
  Footer(g,m.money,m.ny,m.sf,m.first,m.second);
 }
 public void Footer(Graphics surface,string income,string ny,string sf,string first="元旦",string second="春节"){
  g=surface;
  Text("今日已赚",ui,19,ink,116,271,false,94);
  Text(income,ui,opt.IncomeSize,C("ae412b"),243,270,true,158);
  Text(first,ui,19,ink,385,271);
  Text(ny,ui,opt.HolidaySize,ink,464,270,true,105);
  Text(second,ui,19,ink,590,271);
  Text(sf,ui,opt.HolidaySize,ink,668,270,true,111);
  Line(C("b7ad9a"),1.6f,339,259,334,281);Line(C("b7ad9a"),1.6f,544,259,539,281);
 }
}
class Settings:Form {
 public bool leave=false,holidays=false;
 void Today(){
  if(c.ExceptionDay.Date!=DateTime.Today){
   c.ExceptionDay=DateTime.Today;c.Status=0;c.Unpaid=120;c.Early=false;
  }
  c.Unpaid=Math.Min(c.Unpaid,(int)(Shift.Work(c,0,86400)/60));
 }
 void LeaveClick(Point p){
  Today();
  if(p.Y>=133&&p.Y<=183&&p.X>=26&&p.X<474)c.Status=(p.X-26)/112;
  if(c.Status==2){
   if(p.Y>=203&&p.Y<=254){
    int max=(int)Shift.Work(c,0,86400)/60;
    if(p.X>=260&&p.X<=309)c.Unpaid=Math.Max(Math.Min(max,30),((c.Unpaid-1)/30)*30);
    if(p.X>=420&&p.X<475)c.Unpaid=Math.Min(max,((c.Unpaid/30)+1)*30);
   }
   if(p.Y>=263&&p.Y<=313)c.Early=!c.Early;
  }
  warning="";Invalidate();
 }
 void LeavePage(){
  Today();
  T("今天的状态",28,104,16,ink,true,true);T(DateTime.Today.ToString("M 月 d 日"),418,104,14,muted);
  for(int j=0;j<4;j++)Pill(new[]{"正常上班","带薪休假","无薪请假","全天休息"}[j],28+j*112,135,105,44,c.Status==j?sage:white,c.Status==j);
  var plan=new Shift(c,DateTime.Today,86400);
  if(c.Status==2){
   T("今天请假多久？",28,228,16,ink,true,true);
   Pill("−",260,206,48,42,white,true);Pill("+",423,206,48,42,white,true);
   T((c.Unpaid/60.0).ToString("0.##")+" 小时",365,227,16,ink,true);
   T("提前下班",28,284,15,ink,true,true);Switch(430,273,c.Early);
   T(c.Early?"从下班时间往前算，自动跳过午休。":"下班时间不变，按折算后的日薪逐秒累计。",28,309,13,muted,false,true);
  }else{
   T(c.Status==1?"今天带薪休假，按平时的工作时段累计收入。":c.Status==3?"今天不计收入，也不显示下班倒计时。":"按原来的上下班时间和薪资计算。",28,235,15,ink,false,true);
  }
  decimal daily=c.Monthly?c.Pay/c.Days:c.Pay,net=plan.Off?0:daily*(decimal)(plan.Credited/plan.Length);
  Box(28,338,444,102,Hex("f3f6f5"),12);
  T("今日预计到手",44,361,14,muted,false,true);
  T(c.Hide?"••••":"¥"+net.ToString("0.00"),44,402,24,ink,true,true);
  T(plan.Off?"原定休息日":plan.Full?"今天不用上班":F((int)(plan.Finish/60))+" 下班",375,369,15,ink,true);
  T(plan.Off?"不计薪":c.Hide?"金额已隐藏":"少赚 ¥"+(daily-net).ToString("0.00"),375,403,14,muted);
  T("只对今天生效，明天自动恢复原来的工作安排。",28,475,14,muted,false,true);
  if(warning!="")T(warning,28,501,13,rust,false,true);
 }
 void HolidayPage(){
  T("桌面显示",28,106,16,ink,true,true);
  Pill("最近两个节日",28,132,215,40,c.FixedHolidays?white:sage,!c.FixedHolidays);
  Pill("固定元旦和春节",257,132,215,40,c.FixedHolidays?sage:white,c.FixedHolidays);
  var days=Fest.Next(c,DateTime.Today);
  if(c.FixedHolidays){
   T("元旦",28,227,15,ink,true,true);T("春节",270,227,15,ink,true,true);
   T("可以自定义目标日期。过后自动回到下一次节日当天。",28,280,13,muted,false,true);
   Pill("恢复节日日期",28,309,145,36,white);
  }else{
   T("接下来的节日",28,207,15,ink,true,true);
   for(int j=0;j<6&&j<days.Count;j++){
    var v=days[j];int x=28+j%2*229,y=232+j/2*59;
    Box(x,y,215,49,j<2?Hex("e7f1ed"):Hex("f4f5f6"),9);
    T(v.Name,x+13,y+24,15,ink,true,true);T(v.Day.ToString("MM/dd"),x+92,y+24,14,muted);
    T(v.Label(DateTime.Today),x+171,y+24,14,ink,true);
   }
   T("前两项显示在桌面。节日当天显示“今天”，次日自动递补。",28,439,13,muted,false,true);
  }
  T(warning!=""?warning:"按节日当天倒数，不含调休和连休安排。",28,480,13,warning!=""?rust:muted,false,true);
 }
 void HolidayClick(Point p){
  if(p.Y>=132&&p.Y<=172){c.FixedHolidays=p.X>=250;RefreshFields();return;}
  if(c.FixedHolidays&&p.Y>=309&&p.Y<=346&&p.X<=173){
   c.NewYear=c.Festival=DateTime.Today.AddDays(-1);
   var days=Fest.Next(c,DateTime.Today);
   boxes["元旦"].Text=days[0].Day.ToString("yyyy-MM-dd");boxes["春节"].Text=days[1].Day.ToString("yyyy-MM-dd");Invalidate();
  }
 }

 public Options c;
 public bool Preview,Quit,more,display; public int story=-1;
 float k;string warning="";
 static Color Hex(string s){return ColorTranslator.FromHtml("#"+s);}
 Color ink=Hex("1b242b"),paper=Color.White,white=Color.White,sage=Hex("e1eae8"),muted=Hex("495461"),orange=Hex("e1eae8"),rust=Hex("a5372b");
  Dictionary<string,TextBox> boxes=new Dictionary<string,TextBox>();
 Dictionary<string,Rectangle> fields=new Dictionary<string,Rectangle>();
 Dictionary<Rectangle,Action> buttons=new Dictionary<Rectangle,Action>();
 Point over=new Point(-10,-10),down;bool dragging;
 int R(float n){return (int)Math.Round(k*n);}
 static string F(int n){return string.Format("{0:00}:{1:00}",n/60,n%60);}
 public static GraphicsPath Round(float x,float y,float w,float h,float r){
  var p=new GraphicsPath();float d=2*r;p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
 }
 void Field(string name,int x,int y,int w,string text,int max){
  var t=new TextBox{Font=new Font("Microsoft YaHei UI",15*k,FontStyle.Regular,GraphicsUnit.Pixel),Text=text,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.None,BackColor=white,ForeColor=ink,MaxLength=max,AccessibleName=name};
  t.SetBounds(R(x+6),R(y+17)-t.PreferredHeight/2,R(w-12),t.PreferredHeight);
  t.GotFocus+=delegate{Invalidate();};t.LostFocus+=delegate{Invalidate();};
  t.Enter+=delegate{BeginInvoke((Action)delegate{if(!t.IsDisposed&&t.Focused)t.SelectAll();});};
  t.TextChanged+=delegate{if(warning!=""){warning="";Invalidate();}};
  fields[name]=new Rectangle(x,y,w,34);boxes[name]=t;Controls.Add(t);
 }
 void Btn(int x,int y,int w,int h,Action fn){buttons.Add(new Rectangle(x,y,w,h),fn);}
 void RefreshFields(){
  foreach(var pair in boxes){
   string n=pair.Key;
   pair.Value.Visible=n=="分钟"?more&&!c.Keep:n=="元旦"||n=="春节"?holidays&&c.FixedHolidays:
    !holidays&&!more&&!leave&&!display&&(n=="折算天数"?c.Monthly:n.StartsWith("午休")?c.Pause:true);
  }
  warning="";Invalidate();
 }
 public Settings(Options o,bool special=false){more=special;
  c=o.Copy();FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;KeyPreview=true;BackColor=paper;Text="骑车回家 · 设置";
  using(var gr=CreateGraphics()){k=Math.Min(gr.DpiX/96f,(Screen.PrimaryScreen.WorkingArea.Height-36)/594f);}
  Size=new Size(R(500),R(594));
  using(var p=Round(0,0,Width,Height,R(23)))Region=new Region(p);
  Today();
  Field("分钟",302,265,84,o.Minutes.ToString(),4);
  Field("上班",141,139,144,F(c.Start),5);Field("下班",328,139,144,F(c.End),5);
  Field("午休开始",141,185,144,F(c.Lunch),5);Field("午休结束",328,185,144,F(c.Resume),5);
  Field("到手金额",141,248,125,c.Pay.ToString("0.##"),9);
  Field("折算天数",397,248,75,c.Days.ToString("0.##"),5);
  var defaults=c.Copy();defaults.FixedHolidays=true;var dates=Fest.Next(defaults,DateTime.Today);
  Field("元旦",81,210,149,dates[0].Day.ToString("yyyy-MM-dd"),10);Field("春节",323,210,149,dates[1].Day.ToString("yyyy-MM-dd"),10);
  Btn(439,16,42,40,delegate{DialogResult=DialogResult.Cancel;});
  for(int i=0;i<3;i++){int v=i;Btn(141+i*113,93,105,34,delegate{c.Week=v+5;});}
  Btn(26,185,103,34,delegate{c.Pause=!c.Pause;});
  Btn(26,248,51,34,delegate{c.Monthly=false;});Btn(77,248,52,34,delegate{c.Monthly=true;});
  Btn(303,329,169,34,delegate{try{ReadBase();leave=true;}catch(Exception ex){warning=ex.Message;Invalidate();}});
  Btn(26,398,135,34,delegate{c.Pin=!c.Pin;});Btn(185,398,135,34,delegate{c.Hide=!c.Hide;});Btn(340,398,135,34,delegate{c.Still=!c.Still;});
  Btn(141,446,38,32,delegate{c.Width=Math.Max(360,c.Width-40);});
  Btn(285,446,38,32,delegate{c.Width=Math.Min(1040,c.Width+40);});
  Btn(340,446,132,32,delegate{Preview=true;Commit();});
  Btn(28,532,98,40,delegate{Quit=true;DialogResult=DialogResult.Abort;});
  Btn(236,532,100,40,delegate{DialogResult=DialogResult.Cancel;});
  Btn(348,532,124,40,delegate{Preview=false;Commit();});
  RefreshFields();
 }
 int Clock(string name){
  string s=boxes[name].Text.Trim().Replace('：',':');
  DateTime parsed;
  if(!DateTime.TryParseExact(s,new[]{"HH:mm","H:mm","HHmm","Hmm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out parsed))throw new Exception(name+"时间请按 09:00 格式填写");
  return parsed.Hour*60+parsed.Minute;
 }
 DateTime Date(string n){
  DateTime d;
  if(!DateTime.TryParseExact(boxes[n].Text.Trim(),new[]{"yyyy-MM-dd","yyyy-M-d","yyyyMMdd","yyyy/M/d"},CultureInfo.InvariantCulture,DateTimeStyles.None,out d)||d.Year<1901||d.Year>2100)throw new Exception(n+"日期请按 2027-01-01 格式填写，年份限 1901 至 2100");
  return d;
 }
 void ReadBase(){
   int minutes;if(!int.TryParse(boxes["分钟"].Text,out minutes)||minutes<1||minutes>1440){if(!c.Keep){display=false;leave=false;holidays=false;more=true;RefreshFields();throw new Exception("请输入 1 到 1440 分钟");}}else c.Minutes=minutes;
   c.Start=Clock("上班");c.End=Clock("下班");
   if(c.Start>=c.End)throw new Exception("下班时间须晚于上班时间，仅支持当天班次");
   if(c.Pause){c.Lunch=Clock("午休开始");c.Resume=Clock("午休结束");if(c.Start>=c.Lunch||c.Lunch>=c.Resume||c.Resume>=c.End)throw new Exception("请把午休起止时间设在工作时间内");}
   if(c.FixedHolidays){c.NewYear=Date("元旦");c.Festival=Date("春节");}
   if(!decimal.TryParse(boxes["到手金额"].Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out c.Pay)||c.Pay>999999||c.Pay!=Math.Round(c.Pay,2))throw new Exception("请输入有效的到手金额，最多两位小数");
   if(c.Monthly&&(!decimal.TryParse(boxes["折算天数"].Text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out c.Days)||c.Days<1||c.Days>31))throw new Exception("折算天数请输入 1 至 31 之间的数值");
   if(!c.Valid())throw new Exception("请检查时间和金额");
 }
 public void Commit(){
  try{
   ReadBase();
   Today();
   DialogResult=DialogResult.OK;
  }catch(Exception e){warning=e.Message;Invalidate();}
 }
 protected override void OnShown(EventArgs e){base.OnShown(e);ActiveControl=null;}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(key==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
  if(key==Keys.Enter){Preview=false;Commit();return true;}
  return base.ProcessCmdKey(ref msg,key);
 }
 Point At(MouseEventArgs e){return new Point((int)(e.X/k),(int)(e.Y/k));}
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
  Point p=At(e);
  if(p.Y>=18&&p.Y<=64&&p.X>=26&&p.X<426){
   int page=(p.X-26)/80;
   if(page==3){try{ReadBase();}catch(Exception ex){warning=ex.Message;Invalidate();return;}}
   more=page==1;display=page==2;leave=page==3;holidays=page==4;RefreshFields();return;
  }
  if(holidays&&p.Y>=80&&p.Y<520){HolidayClick(p);return;}
  if(leave&&p.Y>=80&&p.Y<520){LeaveClick(p);return;}
  if(display&&p.Y>=80&&p.Y<520){
    int step=p.X>=300&&p.X<=345?-2:p.X>=427&&p.X<=474?2:0;
    if(p.Y>=190&&p.Y<234)c.IncomeSize=Math.Min(40,Math.Max(16,c.IncomeSize+step));
    if(p.Y>=246&&p.Y<291)c.HolidaySize=Math.Min(40,Math.Max(16,c.HolidaySize+step));
    if(p.Y>=308&&p.Y<368)c.Pin=!c.Pin;
    if(p.Y>=372&&p.Y<433)c.Locked=!c.Locked;
    if(p.Y>=447&&p.Y<489&&p.X>=345){c.IncomeSize=30;c.HolidaySize=26;}
    RefreshFields();return;
  }
  if(more&&p.Y>82&&p.Y<518){
   if(p.Y>=429&&p.Y<=463)c.AutoStories=!c.AutoStories;
   if(p.Y>=127&&p.Y<=170&&p.X>=26&&p.X<474)c.Weather=Math.Min(3,(p.X-26)/112);
   if(p.Y>=221&&p.Y<=259&&p.X>=26&&p.X<474)c.Keep=p.X<250;
   if(p.Y>=374&&p.Y<=422&&p.X>=26&&p.X<474){story=Math.Min(2,(p.X-26)/150);Preview=false;Commit();if(DialogResult!=DialogResult.OK)story=-1;return;}
   if(p.Y>=265&&p.Y<=299&&p.X>=302&&p.X<386&&!c.Keep)boxes["分钟"].Focus();
   RefreshFields();return;
  }
  foreach(var b in buttons)if(b.Key.Contains(p)){
   warning="";b.Value();if(DialogResult==DialogResult.None&&warning=="")RefreshFields();return;
  }
  foreach(var v in fields)if(boxes[v.Key].Visible&&v.Value.Contains(p)){boxes[v.Key].Focus();return;}
  if(p.Y<85){dragging=true;down=e.Location;Capture=true;}
 }
 protected override void OnMouseUp(MouseEventArgs e){dragging=false;Capture=false;base.OnMouseUp(e);}
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);
  if(dragging&&e.Button==MouseButtons.Left){Left+=e.X-down.X;Top+=e.Y-down.Y;return;}
  over=At(e);Cursor=(over.Y<65&&over.X<426)||(leave&&over.Y>150&&over.Y<460)||(display&&over.Y>185&&over.Y<490)||(more&&over.Y>120&&over.Y<420)?Cursors.Hand:Cursors.Default;foreach(var r in buttons.Keys)if(r.Contains(over)){Cursor=Cursors.Hand;break;}Invalidate();
 }
 Graphics g;
 void Box(int x,int y,int w,int h,Color bg,float radius=11,bool border=false){
  using(var p=Round(x,y,w,h,radius))using(var b=new SolidBrush(bg)){
   g.FillPath(b,p);if(border||bg==white)using(var pen=new Pen(Hex(border?"38645d":"c3cbd0"),border?1.6f:1))g.DrawPath(pen,p);
  }
 }
 void T(string t,float x,float y,float sz,Color col,bool bold=false,bool left=false){
  using(var f=new Font("Microsoft YaHei UI",sz,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(col))using(var sf=new StringFormat{Alignment=left?StringAlignment.Near:StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
   g.DrawString(t,f,brush,new PointF(x,y),sf);
 }
 void Pill(string text,int x,int y,int w,int h,Color bg,bool bold=false){
  bool hover=new Rectangle(x,y,w,h).Contains(over);bool save=text=="保存";Box(x,y,w,h,save?Hex("224d46"):bg,9,hover);T(text,x+w/2,y+h/2,14,save?white:ink,bold);
 }
 void Switch(int x,int y,bool on){
  Box(x,y,38,22,on?Hex("285d53"):Hex("bccacc"),11);Box(x+(on?19:3),y+3,16,16,white,8);
 }
 protected override void OnPaint(PaintEventArgs e){
  g=e.Graphics;g.Clear(paper);g.ScaleTransform(k,k);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  int page=holidays?4:leave?3:display?2:more?1:0;
  for(int j=0;j<5;j++){
   int x=26+j*80;
   T(new[]{"工作收入","天气小花","显示设置","今日状态","节日"}[j],x+40,39,15,ink,page==j);
   if(page==j)Box(x+8,60,64,3,ink,1);
  }
  Box(444,20,32,32,white,16,over.X>439&&over.Y<56);
  using(var pen=new Pen(ink,1.9f)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,455,31,465,41);g.DrawLine(pen,455,41,465,31);}
  foreach(int y in (leave||holidays?new[]{80,520}:display?new[]{80,300,436,520}:more?new[]{80,185,327,520}:new[]{80,233,382,520}))using(Pen p=new Pen(Hex("e0e4e6"),1)){g.DrawLine(p,28,y,472,y);}
  foreach(var v in fields){
   var t=boxes[v.Key];if(t.Visible)Box(v.Value.Left,v.Value.Top,v.Value.Width,34,white,10,t.Focused);
  }
  if(holidays)HolidayPage();else if(leave)LeavePage();else if(display){
   T("字号预览",28,104,15,ink,true,true);
   T("示例数据",432,104,13,muted);
   Box(28,124,444,51,Hex("f4f6f7"),10);
   var st=g.Save();g.TranslateTransform(16,149);g.ScaleTransform(.585f,.585f);g.TranslateTransform(0,-270);
   new Scene(){opt=c}.Footer(g,"¥286.50","18 天","54 天");g.Restore(st);
   for(int j=0;j<2;j++){
    int y=211+j*56;
    T(j==0?"今日已赚 · 金额字号":"节日倒计时 · 天数字号",28,y,15,ink,true,true);
    Pill("−",300,y-19,45,38,white,true);T((j==0?c.IncomeSize:c.HolidaySize).ToString(),386,y,17,ink,true);Pill("+",427,y-19,45,38,white,true);
   }
   T("始终置顶",28,323,16,ink,true,true);T("切换到其他窗口时，组件仍在前面。",28,348,14,muted,false,true);Switch(430,325,c.Pin);
   T("锁定位置",28,385,16,ink,true,true);T("防止拖动，仍可双击设置或长按风标。",28,410,14,muted,false,true);Switch(430,387,c.Locked);
   T("字号随组件宽度等比缩放。",28,466,14,muted,false,true);Pill("恢复默认字号",346,448,126,38,white);
   if(warning!="")T(warning,28,500,13,rust,false,true);
  }else if(more){
   T("天气",28,104,16,ink,true,true);T("衣着和路上的风景会一起变",373,104,13,muted);
   for(int j=0;j<4;j++)Pill(new[]{"晴天","阴天","下雨","下雪"}[j],28+112*j,128,105,40,c.Weather==j?sage:white,c.Weather==j);
   T("路边的小花",28,205,16,ink,true,true);
   T("今天 "+c.Flowers.FindAll(d=>d.Date==DateTime.Today).Count+" 朵",413,205,14,muted);
   Pill("保留到今天结束",28,222,216,36,c.Keep?sage:white,c.Keep);Pill("定时消失",255,222,216,36,c.Keep?white:sage,!c.Keep);
   if(!c.Keep){T("每朵花单独计时",28,282,14,muted,false,true);T("分钟",419,282,14,ink);}
   else T("每次松手开一朵花，午夜重新开始。",28,287,14,muted,false,true);
   T("路上的小事",28,350,16,ink,true,true);
   for(int j=0;j<3;j++)Pill(new[]{"捎我一程","冒号也要摸鱼","把太阳带回家"}[j],28+150*j,375,141,44,white,true);
   T("自动播放小故事",28,446,15,ink,true,true);Switch(430,435,c.AutoStories);
   T("工作时每 10 分钟播放一次，下班前自动播放夕阳。",28,471,13,muted,false,true);
   if(warning!="")T(warning,28,500,13,rust,false,true);
  }else{
  T("工作日",28,110,15,ink,true,true);
  Box(141,93,331,34,Hex("f0f2f4"),17);
  for(int i=0;i<3;i++){int x=141+i*113;bool active=c.Week==i+5;Pill(new[]{"周一至周五","周一至周六","每天"}[i],x,93,105,34,active?sage:Color.Transparent,active);}
  T("上下班",28,156,15,ink,true,true);T("至",306,156,14,muted);
  T("午休",28,202,15,ink,true,true);Switch(82,191,c.Pause);
  if(c.Pause)T("至",306,202,14,muted);else T("全天连续计薪",141,202,14,muted,false,true);
  Box(26,248,103,34,Hex("f0f2f4"),17);Box(c.Monthly?77:26,248,52,34,orange,17);
  T("日薪",52,265,14,ink,!c.Monthly);T("月薪",103,265,14,ink,c.Monthly);
  T("元",282,265,14,ink);
  if(c.Monthly)T("折算天数",356,265,14,ink);
  T(c.Monthly?"按税后月薪和折算天数估算，每秒累计。":"填写每日到手金额，按有效工作时间逐秒累计。",28,302,13,muted,false,true);
  T("今日状态",28,346,15,ink,true,true);T(new[]{"正常上班","带薪休假","无薪请假","全天休息"}[c.Status],169,346,15,ink);
  Pill("调整今天的安排",303,329,169,34,white);
  T("置顶",28,415,14,ink,false,true);Switch(101,404,c.Pin);T("隐藏收入",186,415,14,ink,false,true);Switch(267,404,c.Hide);T("减少动效",341,415,14,ink,false,true);Switch(434,404,c.Still);
  T("组件宽度",28,462,15,ink,true,true);
  Pill("−",141,446,38,32,white,true);T(c.Width+" px",232,462,15,ink);Pill("+",285,446,38,32,white,true);
  Pill("保存并预演",340,446,132,32,sage,true);
  T(warning==""?"预演用 16 秒走完一天，结束后自动回到实时时钟。":warning,28,500,13,warning==""?muted:rust,false,true);
  }
  T("退出组件",72,552,14,rust);
  Pill("取消",236,532,100,40,white);Pill("保存",348,532,124,40,orange,true);
 }
}

class Ride:Form {
 static string folder=AppDomain.CurrentDomain.BaseDirectory;
 static string file=Path.Combine(folder,"骑车回家.config.xml");
 double nextEvent=8;int autoIndex=0;DateTime lastSun=DateTime.MinValue;
 bool BeachHit(Point p){return Math.Pow(800.0*p.X/Width-42,2)+Math.Pow(800.0*p.Y/Width-42,2)<34*34;}
 void Schedule(double now){
  if(!Enabled||demo>=0||pressed>=0||wind>=0||c.Still||!c.AutoStories)return;
  DateTime d=DateTime.Now;double sec=d.TimeOfDay.TotalSeconds;
  if(((int)d.DayOfWeek+6)%7>=c.Week)return;
  var plan=new Shift(c,d,sec);if(plan.OnLeave||plan.Full)return;double left=plan.Finish-sec;
  if(left<=7&&left>0&&lastSun!=d.Date){
   lastSun=d.Date;scene.Story=2;tale=now-(7-left);nextEvent=now+600;return;
  }
  if(sec<c.Start*60||left<=18||(c.Pause&&sec>=c.Lunch*60&&sec<c.Resume*60))return;
  if(now<nextEvent||scene.Story>=0)return;
  scene.Story=((sec<43200?0:1)+autoIndex++)%2;tale=now;nextEvent=now+600;
 }
 double pressed=-1,wind=-1,tale=-1;bool PinHit(Point p){return Math.Pow(800.0*p.X/Width-757,2)+Math.Pow(800.0*p.Y/Width-42,2)<34*34;}
 Options c=new Options();
 Stopwatch sw=Stopwatch.StartNew(); double demo=-1;
 Scene scene=new Scene();
 Timer timer=new Timer();
 Point drag;bool moving;
 ToolTip tip=new ToolTip();
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string kind,string title);
 [DllImport("user32.dll")]static extern IntPtr GetLastActivePopup(IntPtr h);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int n);
 void Save(){
  try{c.Flowers.RemoveAll(d=>d<DateTime.Now.AddDays(-1));using(var output=File.Create(file+".tmp"))new XmlSerializer(typeof(Options)).Serialize(output,c);if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);}
  catch(Exception e){MessageBox.Show("无法保存设置。请将程序放在可写目录。\n"+e.Message);}
 }
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 void ApplyPin(){
  TopMost=c.Pin;
  if(IsHandleCreated)SetWindowPos(Handle,new IntPtr(c.Pin?-1:-2),0,0,0,0,0x13);
 }
 void Fit(){
  Size=new Size(c.Width,(int)Math.Round(c.Width*350/800.0));
  var r=Screen.FromPoint(new Point(c.X==int.MinValue?0:c.X,c.Y)).WorkingArea;
  if(c.X==int.MinValue){c.X=r.Right-Width-32;c.Y=r.Top+45;}
  Left=Math.Max(r.Left,Math.Min(c.X,r.Right-Width));Top=Math.Max(r.Top,Math.Min(c.Y,r.Bottom-Height));
  ApplyPin();
  using(GraphicsPath p=new GraphicsPath()){
   int h=Width/17;p.AddArc(0,0,h,h,180,90);p.AddArc(Width-h,0,h,h,270,90);p.AddArc(Width-h,Height-h,h,h,0,90);p.AddArc(0,Height-h,h,h,90,90);p.CloseFigure();Region=new Region(p);
  }
  Invalidate();
 }
 void Edit(bool special){
  demo=-1;
  using(var form=new Settings(c,special)){
   var result=form.ShowDialog(this);if(result==DialogResult.OK){c=form.c;Fit();Save();scene.Story=form.story;wind=pressed=-1;tale=sw.Elapsed.TotalSeconds;if(form.story>=0)nextEvent=tale+600;if(form.Preview)demo=sw.Elapsed.TotalSeconds;Invalidate();}
   if(form.Quit)Close();else ApplyPin();
  }
 }
 public Ride(bool replaySunset=false){
  try{using(var f=File.OpenRead(file)){var o=(Options)new XmlSerializer(typeof(Options)).Deserialize(f);if(o.Valid())c=o;}}catch{}
  if(c.Status<0||c.Status>3)c.Status=0;
  if(c.ViewVersion==0){c.Pin=true;c.ViewVersion=1;}
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
  if(!File.Exists(file))using(Graphics gr=CreateGraphics()){c.Width=gr.DpiX>145?760:gr.DpiX>105?640:480;}
  Text="骑车回家";DoubleBuffered=true;
  Fit();Shown+=delegate{ApplyPin();};
  MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right)Edit(true);};
  tip.InitialDelay=1200;tip.AutoPopDelay=2500;tip.SetToolTip(this,"左上换风景 · 右上蓄力 · 双击设置 · 右键换天气");
  MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left&&BeachHit(e.Location)){if(e.Clicks==1){c.Beach=!c.Beach;Save();Invalidate();}return;}if(e.Button==MouseButtons.Left&&PinHit(e.Location)){pressed=sw.Elapsed.TotalSeconds;wind=-1;demo=-1;scene.Story=-1;Capture=true;return;}if(!c.Locked&&e.Button==MouseButtons.Left&&e.Clicks==1){drag=e.Location;moving=true;Capture=true;}};
  MouseMove+=delegate(object s,MouseEventArgs e){Cursor=PinHit(e.Location)||BeachHit(e.Location)?Cursors.Hand:Cursors.Default;if(moving&&e.Button==MouseButtons.Left)Location=new Point(Left+e.X-drag.X,Top+e.Y-drag.Y);};
  MouseUp+=delegate{
   if(pressed>=0){
    wind=sw.Elapsed.TotalSeconds;scene.Force=.22+.78*Math.Min(1,(wind-pressed)/1.6);wind-=Math.Min(.315,wind-pressed);
    pressed=-1;Capture=false;c.Flowers.Add(DateTime.Now);Save();Invalidate();return;
   }
   if(moving){moving=false;Capture=false;if(c.X!=Left||c.Y!=Top){c.X=Left;c.Y=Top;Fit();Save();}}};
  MouseDoubleClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left&&!PinHit(e.Location)&&!BeachHit(e.Location))Edit(false);};
  Deactivate+=delegate{if(pressed>=0){pressed=-1;Capture=false;}moving=false;};
  Shown+=delegate{
   var current=new Moment(c,DateTime.Now,-1);
   if(replaySunset||(current.arrival>=0&&c.AutoStories&&!c.Still)){scene.Story=2;tale=sw.Elapsed.TotalSeconds;if(current.arrival>=0)lastSun=DateTime.Today;}
  };
  timer.Tick+=delegate{if(demo>=0&&sw.Elapsed.TotalSeconds-demo>=16)demo=-1;timer.Interval=c.Still&&demo<0&&pressed<0&&wind<0&&scene.Story<0?250:40;Invalidate();};timer.Start();
 }
 protected override void OnPaint(PaintEventArgs e){
  double a=sw.Elapsed.TotalSeconds;
  var m=new Moment(c,DateTime.Now,demo<0?-1:a-demo);
  scene.opt=c;scene.Hold=pressed<0?-1:a-pressed;if(wind>=0&&a-wind>=4.12)wind=-1;scene.Wind=wind<0?-1:a-wind;
  Schedule(a);scene.StoryTime=a-tale;if(scene.StoryTime>=10)scene.Story=-1;
  if(c.Still&&demo<0&&pressed<0&&wind<0&&scene.Story<0){a=1;if(m.done&&!m.off){m.arrival=10;m.ride=-1;}}
  scene.Paint(e.Graphics,Width,m,a);
 }
 protected override void OnPaintBackground(PaintEventArgs e){}

 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
 static bool ReplacePrevious(){
  var h=FindWindow(null,"骑车回家");
  if(h==IntPtr.Zero)return true;
  uint pid;GetWindowThreadProcessId(h,out pid);
  try{
   using(var old=Process.GetProcessById((int)pid)){
    if(!string.Equals(old.MainModule.FileName,Path.Combine(folder,"骑车回家·按小时请假.exe"),StringComparison.OrdinalIgnoreCase)&&!string.Equals(old.MainModule.FileName,Path.Combine(folder,"骑车回家·新版.exe"),StringComparison.OrdinalIgnoreCase)&&!string.Equals(old.MainModule.FileName,Path.Combine(folder,"骑车回家.exe"),StringComparison.OrdinalIgnoreCase)&&!string.Equals(old.MainModule.FileName,Path.Combine(folder,"骑车回家·桌面版.exe"),StringComparison.OrdinalIgnoreCase))return true;
    if(!IsWindowEnabled(h)){SetForegroundWindow(GetLastActivePopup(h));MessageBox.Show("请先保存或取消旧版的设置，再打开新版。","骑车回家");return false;}
    if(!PostMessage(h,16,IntPtr.Zero,IntPtr.Zero)||!old.WaitForExit(2500)){MessageBox.Show("请从旧版设置中退出组件，再打开新版。","骑车回家");return false;}
   }
  }catch(ArgumentException){}catch(InvalidOperationException){}
  return true;
 }
 [STAThread]static void Main(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);

  bool first;
  using(var mutex=new System.Threading.Mutex(true,"Local\\BikeHome_Widget_1214_Daily",out first)){
   if(!first){
    var h=FindWindow(null,"骑车回家");if(h!=IntPtr.Zero){ShowWindow(h,9);SetForegroundWindow(GetLastActivePopup(h));}
    return;
   }
   if(ReplacePrevious())Application.Run(new Ride(Array.IndexOf(args,"--play-sunset")>=0));
  }
 }
}







