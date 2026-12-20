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
        for(double now=from;now<=to;now+=0.5)p.Next(t,now);
    }
    static void Tests(){
        Check(Sensor.Decode(100,0x80190000)==75,"TjMax minus delta");
        Check(Sensor.Decode(100,0x80000000)==100,"at TjMax");
        Invalid(100,0x00190000);Invalid(90,0x80000000);Invalid(100,0x807F0000);
        Policy p=new Policy();
        Feed(p,0,6,60);Check(p.Floor==0,"stock");
        p.Next(90,6.5);Check(p.Average==65 && p.Floor==0,"single peak");
        Feed(p,7,15,60);Check(!p.Full && p.Floor==0,"no boost");
        p.Reset();Feed(p,0,2.5,75);Check(p.Floor==0,"start window");
        p.Next(75,3);Check(p.Floor==24,"first step");
        Feed(p,3.5,7.5,75);Check(p.Floor==24,"limit rate");
        p.Next(75,8);Check(p.Floor==27,"second step");
        Feed(p,8.5,12,78);Check(p.Floor==27,"wait");
        Feed(p,12.5,15,78);Check(p.Floor==30,"third step");
        Feed(p,15.5,25,60);Check(p.Floor==30,"cool hold");
        Feed(p,25.5,30,60);Check(p.Floor==27,"drop 300");
        Feed(p,30.5,35,60);Check(p.Floor==24,"drop 300 again");
        Feed(p,35.5,41,60);Check(p.Floor==0,"release");
        p.Reset();Feed(p,0,8,82);Check(p.Floor==34,"sustained >80");
        Feed(p,8.5,12.5,82);Check(p.Floor==34,"do not step every sample");
        p.Next(82,13);Check(p.Floor==37,"escalate");
        Feed(p,13.5,23,82);Check(p.Floor==42,"cap");
        Feed(p,23.5,44.5,82);Check(!p.Full,"before 45");
        p.Next(82,45);Check(p.Full,"45 seconds");
        Feed(p,45.5,56,75);Check(p.Full,"cooldown waits for mean");
        Feed(p,56.5,58,75);Check(!p.Full,"end full");
        p.Reset();Feed(p,0,3,88);Check(p.Floor==42 && !p.Full,"hot");
        Feed(p,3.5,14.5,88);Check(!p.Full,"before 15");
        p.Next(88,15);Check(p.Full,"15 seconds");
        p.Reset();Feed(p,0,10,60);p.Next(95,10.5);
        Check(p.Full && p.Average<66,"raw emergency");
        Feed(p,11,20,70);p.Next(79,20.5);Feed(p,21,30.5,70);
        Check(p.Full,"hot sample resets cooldown");
        p.Next(70,31);Check(!p.Full,"cooldown complete");
        p.Reset();Feed(p,0,5,84);Feed(p,5.5,8,81);
        Check(p.Falling && p.Floor==24,"falling above 80");
        Feed(p,8.5,41,85);Feed(p,41.5,45,82);
        Check(p.Falling && !p.Full,"falling at 45");
        Feed(p,45.5,50,82);Check(p.Full,"plateau still hot");
        p.Reset();Feed(p,0,13,90);Feed(p,23,26,90);
        Check(!p.Full,"gap resets sustained time");
        p.Next(95,32);Check(p.Full,"emergency after gap");
        Feed(p,33,41,65);Feed(p,60,64,65);Check(p.Full,"gap during cooldown");
        p.Reset();Feed(p,0,60,80);Check(!p.Full && p.Floor==30,"80 is not above 80");
        p.Reset();Feed(p,0,8,86);Check(p.Floor==38,"85-88 target");
        p.Reset();p.Next(95,0);Check(p.Full,"emergency at startup");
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
                        if(i<19)Thread.Sleep(500);
                    }
                }
            }
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
