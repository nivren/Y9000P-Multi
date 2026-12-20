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
    static int Main(string[] args){
        try{
            Tests();
            Console.WriteLine(n+" policy and DTS checks passed.");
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
