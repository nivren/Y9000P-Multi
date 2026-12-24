using System;
using System.Threading;
class Verify {
    static int n;
    static void Check(bool value,string message){
        if(!value)throw new Exception("Check failed: "+message);
        n++;
    }
    static void Invalid(int tj,ulong status){
        try{Sensor.Decode(tj,status);}catch(Exception){n++;return;}
        throw new Exception("Invalid DTS sample accepted");
    }
    static void Feed(Policy p,double from,double to,double t){
        for(double now=from;now<=to;now+=Policy.SampleMs/1000.0)p.Next(t,now);
    }
    static void Tests(){
        Check(Sensor.Decode(100,0x80190000)==75,"TjMax minus delta");
        Check(Sensor.Decode(100,0x80000000)==100,"at TjMax");
        Invalid(100,0x00190000);Invalid(90,0x80000000);Invalid(100,0x807F0000);
        Policy p=new Policy();
        Check(Policy.SampleMs==2000,"2 s sampling");
        Feed(p,0,20,60);Check(p.Floor==0,"stock");
        p.Next(90,22);Check(p.Average==66 && p.Floor==0,"single peak");
        Feed(p,24,32,60);Check(!p.Full && p.Floor==0 && p.Average==60,"no boost");
        Feed(p,34,36,76);Check(p.Average>66 && p.Floor==0,"wait for confirmation");
        Feed(p,38,50,60);Check(p.Floor==0,"avoid chasing a short burst");
        p.Reset();Feed(p,0,8,75);Check(p.Floor==0,"start window");
        p.Next(75,10);Check(p.Floor==24,"first step");
        Feed(p,12,14,75);Check(p.Floor==24,"rate limit");
        p.Next(75,16);Check(p.Floor==27,"second step");
        Feed(p,18,20,78);Check(p.Floor==27,"wait");
        Feed(p,22,26,78);Check(p.Floor==30,"third step");
        Feed(p,28,36,60);Check(p.Floor==30,"cool hold");
        Feed(p,38,42,60);Check(p.Floor==27,"drop 300");
        Feed(p,44,48,60);Check(p.Floor==24,"drop 300 again");
        Feed(p,50,56,60);Check(p.Floor==0,"release");
        p.Reset();Feed(p,0,20,50);Feed(p,22,24,82);
        Check(p.Floor==0,"two hot samples");
        p.Next(82,26);Check(p.Floor==34 && p.Average<80,"hot bypasses cold mean");
        Feed(p,28,30,82);Check(p.Floor==34,"do not step every sample");
        p.Next(82,32);Check(p.Floor==37,"escalate");
        Feed(p,34,44,82);Check(p.Floor==42,"cap");
        Feed(p,46,66,82);Check(!p.Full,"before 45");
        p.Next(82,68);Check(p.Full,"first sample after 45 seconds");
        Feed(p,70,86,75);Check(p.Full,"cooldown waits for mean");
        p.Next(75,88);Check(!p.Full,"end full");
        p.Reset();Feed(p,0,4,88);Check(p.Floor==42 && !p.Full,"hot startup");
        Feed(p,6,14,88);Check(!p.Full,"before 15");
        p.Next(88,16);Check(p.Full,"first sample after 15");
        p.Reset();Feed(p,0,20,50);p.Next(95,22);
        Check(p.Full && p.Average<66,"raw emergency");
        Feed(p,24,32,70);p.Next(79,34);Feed(p,36,44,70);
        Check(p.Full,"hot sample resets cooldown");
        p.Next(70,46);Check(!p.Full,"cooldown complete");
        p.Reset();Feed(p,0,6,84);Feed(p,8,12,81);
        Check(p.Falling && p.Floor==34,"falling above 80");
        Feed(p,14,38,85);Feed(p,40,46,82);
        Check(p.Falling && !p.Full,"falling at 45");
        Feed(p,48,56,82);Check(p.Full,"plateau still hot");
        p.Reset();Feed(p,0,12,90);Feed(p,22,26,90);
        Check(!p.Full,"gap resets sustained time");
        p.Next(95,32);Check(p.Full,"emergency after gap");
        Feed(p,34,42,65);Feed(p,60,64,65);Check(p.Full,"gap during cooldown");
        p.Reset();Feed(p,0,60,80);Check(!p.Full && p.Floor==30,"80 is not above 80");
        p.Reset();Feed(p,0,4,86);Check(p.Floor==38,"85-88 target");
        p.Reset();p.Next(95,0);Check(p.Full,"emergency at startup");
        p.Reset();Feed(p,0,16,55);p.Next(90,18);p.Next(87,20);p.Next(84,22);
        Check(p.Floor==0,"rapid retreat before mean catches up");
        p.Reset();Feed(p,0,14,90);p.Next(79,16);Check(!p.Full,"cool sample vetoes full");
        p.Reset();Feed(p,0,14,76);Feed(p,16,22,74);
        Check(p.Falling,"compare two 8 s blocks");
        p.Next(80,24);Check(!p.Falling,"rebound");
        p.Reset();Feed(p,0,16,55);Feed(p,18,20,92);p.Next(92,26);
        Check(p.Floor==0,"missed period breaks hot streak");
        p.Reset();Feed(p,0,16,55);p.Next(81,18.01);p.Next(82,20.03);p.Next(83,22.05);
        Check(p.Floor==34 && p.Average<80,"timer jitter");
        p.Reset();Feed(p,0,10,74);Feed(p,12,16,86);
        Check(p.Floor==38,"fast after normal floor");
        p.Reset();Feed(p,0,16,60);p.Next(88,18);p.Next(88,20);p.Next(81,22);
        Check(p.Floor==34,"use lowest of three hot samples");
        p.Reset();Feed(p,0,16,63);p.Next(93,18);p.Next(58,20);p.Next(64,22);
        Check(p.Average>=66 && p.Floor==0,"no delayed step after rebound below 66");
        p.Reset();Feed(p,0,16,60);p.Next(94,18);Feed(p,20,28,60);
        Check(p.Floor==0 && !p.Full,"single 94 stays quiet");
        p.Reset();Feed(p,0,18,52);Feed(p,20,24,90);
        Check(p.Floor==42 && !p.Full,"severe rise despite previous idle");
        Feed(p,26,34,90);Check(!p.Full,"severe timer has not reached 15");
        p.Next(90,36);Check(p.Full,"severe timer independent of smoothing");
        p.Reset();Feed(p,0,16,60);p.Next(81,18);p.Next(79,20);p.Next(82,22);
        Check(p.Floor<34,"interrupted warm streak");
        p.Reset();Feed(p,0,20,55);p.Next(89,22);p.Next(89,24);p.Next(95,26);
        Check(p.Full,"95 overrides all filters");
    }
    static void ModeTests(){
        var s=new AutoMode();
        Check(s.Ready(true,0),"AC startup");
        foreach(int mode in new int[]{1,2,3,255}){
            s.Remember(mode);
            s.Confirm();
            s.Wake(10);
            Check(!s.Active && !s.Ready(true,15) && s.Ready(true,16),"resume grace");
            s.Remember(2);
            Check(s.Original==mode,"resume preserves initial mode");
            s.Confirm();
            Check(s.ReturnTarget(3,false,true)==(mode==3 ? 0 : mode),"restore initial");
            Check(s.ReturnTarget(2,false,true)==0,"manual mode wins");
            Check(s.ReturnTarget(3,true,true)==0,"manual full wins");
            Check(s.ReturnTarget(3,false,false)==0,"no mode write on battery");
            s.Forget();
        }
        s.Remember(1);
        Check(!s.Ready(false,20) && s.Waiting && !s.Active,"battery standby");
        Check(!s.Ready(true,100) && s.Ready(true,106),"reconnect grace");
        s.Wake(108);
        Check(!s.Ready(false,116) && !s.Ready(true,130) && s.Ready(true,136),"wake on battery");
        Check(s.Original==1,"AC cycle preserves original");
        s.Pause();s.Wake(200);
        Check(s.Paused && !s.Ready(true,300) && !s.Retry(300),"manual pause persists");
        s.Forget();s.Start();
        Check(s.Ready(true,310) && s.Original==0,"explicit resume");
        Check(s.Retry(310) && !s.Ready(true,313) && s.Ready(true,314),"retry delay");
        for(int i=2;i<10;i++)Check(s.Retry(310+4*i),"transient failure");
        Check(!s.Retry(360),"retry cap");
        s.Start();s.Confirm();
        Check(!s.Retry(400),"runtime faults stop");
        bool rejected=false;
        try{s.Remember(0);}catch(InvalidOperationException){rejected=true;}
        Check(rejected && s.Original==0,"unknown mode");
    }
    static void ProfileTests(){
        for(int i=1;i<=3;i++){
            byte[] b=ProfileCheck.Reference(i);
            Check(ProfileCheck.Identify(b,0)==i,"stock profile "+i);
            b[2]++;
            Check(ProfileCheck.Identify(b,0)==0,"custom fan row");
            b=ProfileCheck.Reference(i);b[70]++;
            Check(ProfileCheck.Identify(b,0)==0,"custom threshold");
        }
        var raised=ProfileCheck.Reference(3);
        for(int j=1;j<=18;j++)raised[j]=(byte)Math.Max((int)raised[j],27);
        Check(ProfileCheck.Identify(raised,27)==4,"previous floor");
        Check(ProfileCheck.Identify(raised,24)==0,"foreign floor");
        Check(ProfileCheck.Identify(raised,0)==0,"no floor history");
        var s=new AutoMode();
        s.Remember(2);s.Confirm();s.Wake(10);
        Check(!s.RequestReload(0) && !s.RequestReload(0),"never reset unknown table");
        Check(!s.RequestReload(2) && !s.RequestReload(3),"late EC convergence");
        Check(!s.RequestReload(2) && s.RequestReload(2),"confirmed stale balanced curve");
        Check(!s.RequestReload(2) && !s.RequestReload(2),"only once");
        Check(s.Original==2,"preserve return target");
        s.Wake(50);
        Check(!s.RequestReload(1) && !s.RequestReload(2),"unstable profile");
        Check(!s.RequestReload(4) && s.RequestReload(4),"stale owned floor");
        s.Confirm();
        Check(!s.RequestReload(2) && !s.RequestReload(2),"active session");
        s.Pause();s.Wake(60);
        Check(!s.RequestReload(1) && !s.RequestReload(1),"paused session");
    }
    static int Main(string[] args){
        try{
            Tests();ModeTests();ProfileTests();
            Console.WriteLine(n+" policy, mode and DTS checks passed.");
            if(Array.IndexOf(args,"--sensor")>=0){
                using(var sensor=new Sensor()){
                    for(int i=0;i<20;i++){
                        int hot=sensor.Read();
                        Console.WriteLine("{0:HH:mm:ss.fff} DTS {1} max={2}",DateTime.Now,string.Join(",",sensor.Cores),hot);
                        if(i<19)Thread.Sleep(Policy.SampleMs);
                    }
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
