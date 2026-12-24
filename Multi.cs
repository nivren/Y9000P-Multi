// GPL-3.0. Controller for the measured 82JD performance profile only.
using LegionFanController.Hardware;
// Y9000P 2021H (82JD) / H1CN58WW. Build with .NET Framework 4.8, x64, Windows Forms.
// Only raises RPM entries temporarily. No threshold, startup or power limit changes.
using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Management;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Reflection;

[assembly: AssemblyTitle("LFanPilot")]
[assembly: AssemblyProduct("LFanPilot")]
[assembly: AssemblyCompany("nivren")]
[assembly: AssemblyDescription("联想拯救者 Y9000P 2021H 多档散热工具")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]

// This profile is specific to 82JD H1CN58WW in firmware performance mode.
sealed class Policy {
    public const int SampleMs=2000;
    public const int MeanSeconds=10, TrendSeconds=16;
    public int Floor {get;private set;}
    public bool Full {get;private set;}
    public double Average {get;private set;}
    public bool Falling {get;private set;}
    struct Sample { public double Time, Hot; }
    readonly List<Sample> window=new List<Sample>();
    double below=-1, over=-1, severe=-1, previous=-1, changed=-10, first;
    public void Reset(){
        Full=false;Floor=0;changed=-10;previous=below=over=severe=-1;
        window.Clear();Falling=false;Average=0;
    }
    static double Held(ref double since,bool condition,double now){
        if(!condition){since=-1;return 0;}
        if(since<0)since=now;
        return now-since;
    }
    static int Target(double t){
        return t>=88 ? 42 : t>=85 ? 38 : t>80 ? 34 : t>=76 ? 30 : t>=71 ? 27 : t>=66 ? 24 : 0;
    }
    void Observe(double raw,double now){
        while(window.Count>0 && window[0].Time<=now-TrendSeconds)window.RemoveAt(0);
        window.Add(new Sample{Time=now,Hot=raw});
        double sum=0, older=0, recent=0;
        int count=0, nOld=0, nNew=0;
        foreach(Sample s in window){
            double age=now-s.Time;
            if(age<MeanSeconds){sum+=s.Hot;count++;}
            if(age<TrendSeconds/2){recent+=s.Hot;nNew++;}
            else {older+=s.Hot;nOld++;}
        }
        Average=sum/count;
        // Compare two 8-second blocks. Do not wait for old, cooler history
        // to expire before responding to a new rise.
        Falling=nOld>=3 && nNew>=3 && recent/nNew<=older/nOld-1 && raw<=recent/nNew+1;
    }
    public void Next(double raw,double now){
        if(now<=previous)return;
        // A long sampling gap must not count towards sustained heat or cooldown.
        if(previous<0 || now-previous>4){
            below=over=severe=-1;first=now;window.Clear();Average=0;
        }
        previous=now;
        double priorMean=Average;
        Observe(raw,now);
        double t=Average;
        bool ready=now-first>=MeanSeconds && window.Count>=4;
        // Start timing on actual heat, even when the mean is still low.
        // A brief dip may be bridged by the mean, but never start full speed
        // on a cool sample or solely because of stale heat.
        double warm=Held(ref over,raw>80 || (ready && t>80),now);
        double high=Held(ref severe,raw>=88 || (ready && t>=88),now);
        if(Full){
            if(Held(ref below,raw<=76 && t<=76,now)>=10){
                Full=false;below=over=severe=-1;
            }
            return;
        }
        int n=window.Count;
        bool retreat=n>=3 && raw<window[n-2].Hot && window[n-2].Hot<window[n-3].Hot;
        bool cooling=Falling || retreat || (n>=2 && raw<=window[n-2].Hot && raw<=t-1);
        if(raw>=95 || (!cooling && ((raw>=88 && high>=15) || (raw>80 && warm>=45)))){
            Full=true;Floor=0;below=-1;return;
        }
        // Three consecutive hot samples respond within ~4-6 s, independently
        // of the 10-second mean. A single spike cannot choose the fast target.
        double sustained=n<3 ? 0 : Math.Min(raw,Math.Min(window[n-2].Hot,window[n-3].Hot));
        bool fast=sustained>80;
        if(!ready && !fast)return;
        int goal=ready ? Target(t) : 0;
        int rise=ready ? Math.Min(Target(raw),Math.Min(goal,Target(priorMean))) : 0;
        if(fast)rise=Math.Max(rise,Target(sustained));
        if(fast && now-changed>=5)rise=Math.Max(rise,Math.Min(42,Floor+3));
        if(rise>Floor && !cooling){
            below=-1;
            // Allow the first hot target through even after a normal step.
            if(now-changed<5 && !(fast && Floor<Target(sustained)))return;
            Floor=fast ? rise : Math.Min(rise,Math.Max(24,Floor+3));
            changed=now;
        }else if(Held(ref below,ready && !fast && raw<=80 && t<=77 && goal<Floor,now)>=10 && now-changed>=5){
            Floor=Math.Max(goal,Floor-3);
            if(Floor<24)Floor=0;
            changed=now;
        }
    }
}
// H1CN58WW only. A mode readback can precede the EC table update.
// Compare all backed-up rows before requesting a firmware profile reload.
static class ProfileCheck {
    static readonly int[] Address={0xC535,0xC551,0xC541,0xC560,0xC570,0xC580,0xC591,0xC5A0,0xC5B1,0xC5C0,0xC5D1};
    static readonly int[] Length={1,9,9,10,10,10,10,10,10,10,10};
    static readonly string[] Field={"档位数","风扇1","风扇2","加速","减速","CPU升温","CPU降温","GPU升温","GPU降温","HST升温","HST降温"};
    static readonly byte[][] Stock={
        new byte[]{9,17,19,21,23,26,29,35,38,0,18,18,21,24,26,29,35,38,0,5,5,5,5,2,2,2,2,2,0,5,5,5,5,2,2,2,2,2,0,127,127,127,127,127,127,127,127,127,0,127,127,127,127,127,127,127,127,0,0,54,54,54,54,62,67,70,76,127,0,50,50,50,50,59,63,66,71,0,0,37,41,44,127,127,127,127,127,127,0,34,38,41,127,127,127,127,127,0,0},
        new byte[]{10,17,19,21,23,26,29,35,38,42,18,18,21,24,26,29,35,38,42,5,5,5,5,2,2,2,2,2,2,5,5,5,5,2,2,2,2,2,2,51,51,51,51,61,70,78,83,88,127,48,48,48,48,54,64,73,78,84,0,62,62,62,62,62,67,70,78,82,127,59,59,59,59,59,63,67,74,79,0,37,41,44,127,127,127,127,127,127,127,34,38,41,127,127,127,127,127,127,0},
        new byte[]{10,17,19,21,23,26,29,35,38,45,18,18,21,24,26,29,35,38,45,5,5,5,5,2,2,2,2,2,2,5,5,5,5,2,2,2,2,2,2,51,51,51,51,61,70,74,78,81,127,48,48,48,48,54,64,71,74,77,0,68,68,68,68,68,71,74,77,79,127,63,63,63,63,63,68,71,73,76,0,37,41,44,127,127,127,127,127,127,127,34,38,41,127,127,127,127,127,127,0}
    };
    internal static byte[] Reference(int mode){return (byte[])Stock[mode-1].Clone();}
    internal static int Identify(byte[] values,int previous){
        for(int i=0;i<3;i++)if(System.Linq.Enumerable.SequenceEqual(values,Stock[i]))return i+1;
        if(previous>=24 && previous<=42){
            var expected=Reference(3);
            for(int i=1;i<=18;i++)expected[i]=(byte)Math.Max((int)expected[i],previous);
            if(System.Linq.Enumerable.SequenceEqual(values,expected))return 4;
        }
        return 0;
    }
    internal static int Read(int previous,out string detail){
        var values=new List<byte>();
        detail="";
        for(int r=0;r<Address.Length;r++){
            for(int j=0;j<Length[r];j++){
                byte value=ECUtils.ReadECByte((ushort)(Address[r]+j));
                byte expected=Stock[2][values.Count];
                if(value!=expected && detail=="")
                    detail=Field[r]+"["+(j+1)+"] "+value+"，预期 "+expected;
                values.Add(value);
            }
        }
        return Identify(values.ToArray(),previous);
    }
}
sealed class FloorControl {
    static readonly byte[] Left={17,19,21,23,26,29,35,38,45}, Right={18,18,21,24,26,29,35,38,45};
    bool dirty,ready;
    int limit;
    public int Limit {get{return limit;}}
    static byte[] Raised(byte[] orig,int level){
        byte[] r=(byte[])orig.Clone();
        for(int i=0;i<9;i++) r[i]=(byte)Math.Max((int)r[i],level);
        return r;
    }
    static bool Matches(int addr,byte[] row){
        for(int i=0;i<row.Length;i++)if(ECUtils.ReadECByte((ushort)(addr+i))!=row[i])return false;
        return true;
    }
    static bool StockProfile(){
        return ECUtils.ReadECByte(0xC535)==10 && Matches(0xC580,new byte[]{51,51,51,51,61,70,74,78,81,127}) &&
               Matches(0xC5A0,new byte[]{68,68,68,68,68,71,74,77,79,127});
    }
    static bool At(int n){return Matches(0xC551,Raised(Left,n)) && Matches(0xC541,Raised(Right,n));}
    public int Inspect(int previous,out string detail){
        if(!ready){
            if(!ECUtils.Init())throw new Exception("PawnIO 未就绪");
            ready=true;
        }
        int chip=(ECUtils.ReadECByte(0x2000)<<8)|ECUtils.ReadECByte(0x2001);
        if(chip!=0x8227)throw new Exception("EC 标识异常 "+chip.ToString("X4")+"，预期 8227");
        return ProfileCheck.Read(previous,out detail);
    }
    public void Begin(Firmware fw){
        if(!ready){
            if(!ECUtils.Init())throw new Exception("PawnIO 未就绪");
            ready=true;
        }
        if(fw.Mode!=3 || fw.Full || !Matches(0x2000,new byte[]{0x82,0x27}) || !StockProfile() || !At(0))
            {
                string detail;
                int profile=Inspect(0,out detail);
                throw new Exception("风扇表未就绪，模式 "+fw.Mode+"，全速 "+fw.Full+"，EC 表 "+profile+" "+detail);
            }
        limit=0;dirty=false;
    }
    public void Set(Firmware fw,int value){
        if(value==limit)return;
        if(!ready || value<0 || value>42 || !StockProfile() || !At(limit) || fw.Mode!=3 || fw.Full)
            throw new Exception("风扇曲线已变化，停止控制");
        dirty=true;
        ECWriter.WriteFanRpmPoints(Raised(Left,value),Raised(Right,value));
        if(!At(value))throw new Exception("风扇档位回读失败");
        limit=value;dirty=value>0;
    }
    public void Reconnect(){
        if(ready && dirty && !ECUtils.Reinit())throw new Exception("等待 PawnIO 重新连接");
    }
    public bool Valid(){return ready && StockProfile() && At(limit);}
    public bool Release(Firmware fw){
        if(dirty){
            for(int i=0;i<3;i++){
                try{
                    if(fw.Mode!=3)break;
                    if(!StockProfile()){
                        string detail;
                        int profile=Inspect(0,out detail);
                        if(profile==1 || profile==2){dirty=false;break;}
                        return false;
                    }
                    if(!At(0)) ECWriter.WriteFanRpmPoints(Left,Right);
                    if(At(0))break;
                }catch{if(i==2)return false;}
                Thread.Sleep(100);
            }
            if(dirty && fw.Mode==3 && !At(0))return false;
        }
        limit=0;dirty=false;
        if(ready){ECUtils.Cleanup();ready=false;}
        return true;
    }
}
sealed class Firmware : IDisposable {
    ManagementObject fan, game;
    static ManagementObject Find(string name){
        using(var q=new ManagementObjectSearcher(@"root\WMI","SELECT * FROM "+name))
        using(var result=q.Get()) foreach(ManagementObject obj in result) return obj;
        throw new Exception("未找到联想接口 "+name);
    }
    public Firmware(){
        using(var info=new ManagementObjectSearcher("SELECT Model FROM Win32_ComputerSystem"))
        using(var rows=info.Get()){
            bool ok=false;
            foreach(ManagementObject row in rows) ok=(string)row["Model"]=="82JD";
            if(!ok) throw new Exception("本工具仅适用于 82JD。");
        }
        string bios=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS","BIOSVersion",""));
        if(bios!="H1CN58WW") throw new Exception("仅支持本机 H1CN58WW。");
    }
    public void Bind(){
        var nextFan=Find("LENOVO_FAN_METHOD");
        ManagementObject nextGame;
        try{nextGame=Find("LENOVO_GAMEZONE_DATA");}
        catch{nextFan.Dispose();throw;}
        Dispose();fan=nextFan;game=nextGame;
    }
    static object Call(ManagementObject target,string method,string read,string arg,object val){
        using(var input=arg==null ? null : target.GetMethodParameters(method)) {
            if(arg!=null) input[arg]=val;
            using(var output=target.InvokeMethod(method,input,null)){
                if(read==null) return null; // Verify all writes by reading back the actual state.
                if(output==null || output[read]==null) throw new Exception(method+" 未返回状态");
                return output[read];
            }
        }
    }
    public int Mode { get { return Convert.ToInt32(Call(game,"GetSmartFanMode","Data",null,null)); } }
    public bool Full { get { return (bool)Call(fan,"Fan_Get_FullSpeed","Status",null,null); } }
    public int Rpm(byte id){return Convert.ToInt32(Call(fan,"Fan_GetCurrentFanSpeed","CurrentFanSpeed","FanID",id));}
    public void SetMode(int mode){
        Call(game,"SetSmartFanMode",null,"Data",(uint)mode);
        for(int i=0;i<10;i++){Thread.Sleep(160); if(Mode==mode) return;}
        throw new Exception("固件未确认模式切换");
    }
    public void SetFull(bool on){
        Call(fan,"Fan_Set_FullSpeed",null,"Status",on);
        for(int i=0;i<8;i++){Thread.Sleep(120); if(Full==on) return;}
        throw new Exception("固件未确认全速开关");
    }
    public void Dispose(){if(fan!=null)fan.Dispose();if(game!=null)game.Dispose();fan=game=null;}
}
// Session state is independent of the short-lived emergency full-speed mode.
sealed class AutoMode {
    int suspect;
    bool reloaded;
    public bool RequestReload(int profile){
        bool known=profile==1 || profile==2 || profile==4;
        if(!known || Active || Paused || reloaded){suspect=0;return false;}
        if(suspect!=profile){suspect=profile;return false;}
        reloaded=true;
        return true;
    }
    public int Original {get;private set;}
    public bool Waiting {get;private set;}
    public bool Paused {get;private set;}
    public bool Active {get;private set;}
    public double Due {get;private set;}
    public int Failures {get;private set;}
    public void Remember(int mode){
        if(mode!=1 && mode!=2 && mode!=3 && mode!=255)
            throw new InvalidOperationException("无法识别联想模式 "+mode);
        if(Original==0)Original=mode;
    }
    public int ReturnTarget(int current,bool full,bool ac){
        return ac && current==3 && !full && Original!=3 ? Original : 0;
    }
    public void Start(){
        Paused=false;Active=false;Waiting=false;Due=0;Failures=0;suspect=0;reloaded=false;
    }
    public void Pause(){
        Paused=true;Active=false;Waiting=false;
    }
    public void Forget(){Original=0;}
    public void Wake(double now){
        if(Paused)return;
        Active=false;Due=now+6;Failures=0;suspect=0;reloaded=false;
    }
    public bool Ready(bool ac,double now){
        if(Paused)return false;
        if(!ac){Active=false;Waiting=true;return false;}
        if(Waiting){Waiting=false;Wake(now);}
        return now>=Due;
    }
    public bool Retry(double now){
        if(Active || Paused || ++Failures>=10)return false;
        Due=now+4;
        return true;
    }
    public void Confirm(){Active=true;Failures=0;}
}
sealed class FanTray : ApplicationContext {
    readonly Firmware fw;
    readonly FloorControl floors=new FloorControl();
    readonly Policy policy=new Policy();
    Sensor sensor;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly NotifyIcon icon=new NotifyIcon();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly ToolStripMenuItem state=new ToolStripMenuItem("准备中"), rpm=new ToolStripMenuItem("检查风扇"), pause=new ToolStripMenuItem("暂停并恢复原模式");
    readonly AutoMode session=new AutoMode();
    bool owned, closing, suspended, cleanup;
    int beforeSleep;
    static bool verbose;
    DateTime lastTick=DateTime.UtcNow;
    double lastRpm=-10, lastTrace=-60, started;
    int speed1, speed2, samples;
    string recent="", iconKey="";
    Icon drawing;
    static StreamWriter trace;
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    static void Log(string line){
        try{ if(trace!=null && trace.BaseStream.Length<1048576)trace.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" "+line); }catch{}
    }
    static bool Plugged {get{return SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Online;}}
    void PaintIcon(string title,Color bg){
        string key=title+bg.Name;
        if(iconKey==key) return;
        using(var b=new Bitmap(32,32))
        using(var g=Graphics.FromImage(b))
        using(var font=new Font("Segoe UI",title.Length>2 ? 15 : 20,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.Clear(bg);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(title,font,Brushes.White,new RectangleF(-2,-1,36,33),fmt);
            IntPtr handle=b.GetHicon();
            try{
                using(var temp=Icon.FromHandle(handle)){
                    var old=drawing; drawing=(Icon)temp.Clone(); icon.Icon=drawing;
                    if(old!=null) old.Dispose();
                }
            }finally{DestroyIcon(handle);}
        }
        iconKey=key;
    }
    void Notify(string msg){
        Log(msg);
        icon.ShowBalloonTip(4500,"LFanPilot",msg,ToolTipIcon.Info);
    }
    public FanTray(Firmware device){
        fw=device;
        var menu=new ContextMenuStrip();
        menu.Items.Add("LFanPilot  ·  v1.0.0").Enabled=false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(state);menu.Items.Add(rpm);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("接电自动切换野兽模式 · 唤醒后恢复").Enabled=false;
        menu.Items.Add("Intel DTS 多档  ·  2400–4200 转/分").Enabled=false;
        menu.Items.Add("持续过热或 ≥95°C 才强制全速").Enabled=false;
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(pause);
        pause.Click+=delegate{
            if(session.Paused){
                session.Start();suspended=false;lastTick=DateTime.UtcNow;pause.Text="暂停并恢复原模式";Tick();
            }
            else StopPolicy("已暂停");
        };
        menu.Items.Add("关于 LFanPilot",null,delegate{MessageBox.Show("LFanPilot  v1.0.0\n联想拯救者 Y9000P 2021H 多档散热工具\n\nnivren  ·  GPL-3.0\ngithub.com/nivren/LFanPilot","关于 LFanPilot",MessageBoxButtons.OK,MessageBoxIcon.Information);});
        menu.Items.Add("恢复原模式并退出",null,delegate{ExitThread();});
        icon.ContextMenuStrip=menu;
        icon.DoubleClick+=delegate{Notify(state.Text+"\n"+rpm.Text+"\n右键可暂停或退出。");};
        icon.Text="LFanPilot";
        PaintIcon("°C",Color.SteelBlue);
        icon.Visible=true;
        timer.Interval=Policy.SampleMs;
        timer.Tick+=delegate{Tick();};timer.Start();
        SystemEvents.SessionEnding+=OnEnd;
        SystemEvents.PowerModeChanged+=OnPower;
        Tick();
        if(session.Active) Notify("野兽模式已就绪。唤醒后自动恢复调速，右键暂停或退出可恢复原模式。");
    }
    void OnEnd(object sender,SessionEndingEventArgs e){lock(policy){session.Pause();Restore();}}
    void OnPower(object sender,PowerModeChangedEventArgs e){
        lock(policy){
            if(closing || session.Paused)return;
            if(e.Mode==PowerModes.Suspend){
                suspended=true;lastTick=DateTime.UtcNow;
                beforeSleep=floors.Limit;
                session.Wake(clock.Elapsed.TotalSeconds);
                cleanup=!ReleaseControl();
                Log("挂起，保留原模式 "+session.Original);
            }else if(e.Mode==PowerModes.Resume){
                ScheduleResume();
            }
        }
    }
    void ScheduleResume(){
        if(session.Active)beforeSleep=floors.Limit;
        suspended=false;cleanup=true;lastTick=DateTime.UtcNow;
        session.Wake(clock.Elapsed.TotalSeconds);
        Log("唤醒，等待供电和固件就绪");
    }
    void Pending(string message){
        if(state.Text==message)return;
        state.Text=message;rpm.Text="将自动重试，右键可暂停";
        icon.Text="LFanPilot · "+message;PaintIcon("…",Color.SteelBlue);Log(message);
    }
    static bool EditorOpen(){
        var editors=Process.GetProcessesByName("Lenovo Fan Controller");
        foreach(var p in editors)p.Dispose();
        return editors.Length>0;
    }
    void Boost(double now){
        if(fw.Full || fw.Mode!=3 || !Plugged) throw new Exception("运行模式已变化，请确认后恢复");
        owned=true;
        fw.SetMode(255);Thread.Sleep(350);
        if(!Plugged || fw.Mode!=255)throw new Exception("未进入自定义模式");
        fw.SetFull(true);
        started=now;lastRpm=-10;
        Log("全速开关已确认，原模式 "+session.Original);
    }
    bool Restore(){
        lock(policy){
            if(!ReleaseControl())return false;
            if(session.Original==0)return true;
            try{
                int mode=fw.Mode;
                int target=session.ReturnTarget(mode,fw.Full,Plugged);
                if(target!=0){
                    fw.SetMode(target);
                    Log("已恢复原模式 "+target);
                }
                session.Forget();
                return true;
            }catch(Exception ex){Log("恢复原模式失败 "+ex.Message);return false;}
        }
    }
    // Emergency cooldown, suspend and AC loss keep the original session target.
    bool ReleaseControl(){
        lastRpm=-10;
        policy.Reset();
        if(sensor!=null){sensor.Dispose();sensor=null;}
        try{if(!floors.Release(fw))return false;}catch(Exception ex){Log(ex.Message);return false;}
        if(!owned)return true;
        for(int i=0;i<3;i++){
            try{
                int mode=fw.Mode;
                if(mode==255){
                    if(fw.Full)fw.SetFull(false);
                    if(Plugged && fw.Mode==255) fw.SetMode(3);
                }
                if(fw.Full)throw new Exception("仍在全速");
                Log("已解除全速，模式 "+fw.Mode);
                owned=false;lastRpm=-10;return true;
            }catch(Exception ex){Log("恢复重试 "+ex.Message);Thread.Sleep(250);}
        }
        return false;
    }
    void StopPolicy(string reason){
        session.Pause();
        bool ok=Restore();
        if(!ok)reason="恢复未确认，请按 Fn+Q 切换模式并检查全速开关";
        state.Text=reason=="已暂停" ? reason : "已暂停  ·  "+reason;
        pause.Text="重新启用自动散热";
        rpm.Text="请检查 PawnIO、供电和联想模式";
        icon.Text="LFanPilot 已暂停";
        PaintIcon("Ⅱ",Color.DimGray);
        Notify(reason);
    }
    void Tick(){lock(policy) TickCore();}
    void TickCore(){
        if(closing || session.Paused)return;
        var utc=DateTime.UtcNow;
        // A timer gap also covers a missed power notification.
        double now=clock.Elapsed.TotalSeconds;
        if((utc-lastTick).TotalSeconds>25 || (suspended && now>=session.Due))ScheduleResume();
        lastTick=utc;
        if(suspended)return;
        try{
            bool ac=Plugged;
            if(!session.Ready(ac,now)){
                if(!ac){
                    if(!ReleaseControl())cleanup=true;
                    Pending("等待交流电，接电后自动恢复");
                }else Pending("等待联想固件就绪");
                return;
            }
            if(EditorOpen()){StopPolicy("请先退出 Legion Fan Controller 编辑器");return;}
            if(!session.Active){
                fw.Bind();
                if(cleanup){
                    floors.Reconnect();
                    if(!ReleaseControl())throw new Exception("上次控制尚未释放");
                    cleanup=false;
                }
            }
            if(sensor==null)sensor=new Sensor();
            double hot=sensor.Read();
            samples++;
            int mode=fw.Mode;
            bool full=fw.Full;
            if(!session.Active){
                if(full){StopPolicy("请先关闭手动全速");return;}
                session.Remember(mode);
                if(mode!=3){
                    if(!Plugged || fw.Mode!=mode || fw.Full)throw new Exception("供电或模式正在变化");
                    Log("自动切换至野兽模式，当前 "+mode+"，原模式 "+session.Original);
                    fw.SetMode(3);
                    Thread.Sleep(350);
                }
                if(!Plugged || fw.Mode!=3 || fw.Full)throw new Exception("等待野兽模式生效");
                string detail;
                int profile=floors.Inspect(beforeSleep,out detail);
                Log("初始化 WMI="+fw.Mode+" EC="+profile+" 休眠前下限="+beforeSleep+" "+detail);
                if(session.RequestReload(profile)){
                    // Only a confirmed stock table (or our previous floor).
                    // Never write guessed EC values to correct a mismatch.
                    string check;
                    if(floors.Inspect(beforeSleep,out check)!=profile || EditorOpen() || !Plugged || fw.Full || fw.Mode!=3)
                        throw new Exception("模式或风扇表正在变化");
                    Log("两次确认模式与已知曲线不符，请求固件重新加载");
                    fw.SetMode(2);
                    Thread.Sleep(700);
                    if(!Plugged || fw.Full || fw.Mode!=2 || EditorOpen())throw new Exception("等待联想模式稳定");
                    fw.SetMode(3);
                    Thread.Sleep(700);
                    profile=floors.Inspect(beforeSleep,out detail);
                    Log("重新加载后 WMI="+fw.Mode+" EC="+profile+" "+detail);
                }
                if(profile!=3)throw new Exception("风扇表未就绪，EC 表 "+profile+"，"+detail+"。未写入");
                Thread.Sleep(350);
                if(!Plugged || EditorOpen())throw new Exception("供电或调速工具状态已变化");
                floors.Begin(fw);
                beforeSleep=0;
                session.Confirm();
                Log("开始监测 Intel DTS 8 核，野兽模式已确认，原模式 "+session.Original);
                recent="";
            }else if(mode!=(owned ? 255 : 3) || full!=owned){
                session.Forget();
                StopPolicy("检测到手动切换，已让出风扇控制");return;
            }
            now=clock.Elapsed.TotalSeconds;
            policy.Next(hot,now);
            double mean=policy.Average;
            if(policy.Full && !owned){
                if(!floors.Release(fw))throw new Exception("无法恢复原厂表");
                Boost(now);
            }else if(!policy.Full && owned){
                if(!ReleaseControl())throw new Exception("解除全速未获确认");
                floors.Begin(fw);
            }else if(!owned){
                floors.Set(fw,policy.Floor);
            }
            if(now-lastRpm>=1.8){
                if(!owned && !floors.Valid())throw new Exception("风扇表校验失败，请检查模式");
                speed1=fw.Rpm(0);speed2=fw.Rpm(1);lastRpm=now;
                if(owned && now-started>12 && Math.Min(speed1,speed2)<4000)
                    throw new Exception("全速指令下转速偏低，请检查两侧风扇");
            }
            string label=owned ? "应急全速" : floors.Limit==0 ? "原厂自动" : "最低 "+(floors.Limit*100);
            state.Text=string.Format("DTS {0:0}°C  ·  {3}秒均温 {1:0.0}°C  ·  {2}",hot,mean,label,Policy.MeanSeconds);
            rpm.Text=string.Format("双风扇  {0} / {1} 转/分",speed1,speed2);
            icon.Text="LFanPilot  "+state.Text+"\n"+speed1+" / "+speed2+" RPM";
            PaintIcon(Math.Round(hot,MidpointRounding.AwayFromZero).ToString(),owned ? Color.FromArgb(186,66,15) : floors.Limit>0 ? Color.FromArgb(34,88,180) : Color.FromArgb(8,105,125));
            if((verbose && now-lastTrace>=3) || recent!=label){Log(state.Text+"  "+rpm.Text+"  采样 #"+samples);lastTrace=now;recent=label;}
        }catch(Exception ex){
            if(session.Retry(clock.Elapsed.TotalSeconds)){
                Log("初始化重试 "+session.Failures+" "+ex.Message);
                cleanup=true;
                Pending("等待温度和风扇接口就绪");
            }else StopPolicy(ex.Message);
        }
    }
    protected override void ExitThreadCore(){
        closing=true;
        timer.Stop();
        SystemEvents.SessionEnding-=OnEnd;
        SystemEvents.PowerModeChanged-=OnPower;
        if(!Restore())MessageBox.Show("恢复未确认，请按 Fn+Q 切换模式并检查是否已解除全速。","LFanPilot");
        icon.Visible=false;icon.Dispose();
        if(drawing!=null)drawing.Dispose();
        timer.Dispose();
        base.ExitThreadCore();
    }
    [STAThread]
    static void Main(string[] args){
        Application.EnableVisualStyles();
        bool first;
        using(var single=new Mutex(true,@"Local\Y9000P_82JD_CoreFan_v1",out first)){
            if(!first){MessageBox.Show("已有调速程序在运行，请先退出。","LFanPilot");return;}
            try{
                try{
                    verbose=args.Length==1 && args[0]=="/trace";
                    string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LFanPilot","Logs");
                    Directory.CreateDirectory(folder);
                    string file=Path.Combine(folder,"LFanPilot-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".log");
                    trace=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.ReadWrite));
                    trace.AutoFlush=true;
                }catch{trace=null;}
                using(var device=new Firmware())
                using(var app=new FanTray(device)){
                    try{Application.Run(app);}finally{app.Restore();}
                }
            }catch(Exception ex){Log(ex.ToString());MessageBox.Show(ex.Message,"LFanPilot");}
            finally{if(trace!=null) trace.Dispose();}
        }
    }
}
