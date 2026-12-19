using System;
class Verify {
 static int n;
 static void Check(bool value){if(!value)throw new Exception("Check failed "+(n+1)); n++;}
 static void Main(string[] args){
   Policy p=new Policy();
   p.Next(60,0);Check(p.Floor==0);p.Next(85,5);Check(!p.Full && p.Floor==24);
   p.Next(65,10);p.Next(63,15);p.Next(62,20);Check(p.Floor==0);
   p.Next(75,25);Check(p.Floor==24);p.Next(76,30);Check(p.Floor==27);
   p.Next(81,35);Check(p.Floor==30);p.Next(83,40);Check(p.Floor==34);
   p.Next(82,45);Check(p.Floor==34);p.Next(81,50);Check(p.Floor==34);
   p.Next(85,55);Check(p.Floor==38);p.Next(85,60);Check(p.Floor==41);
   p.Next(85,65);Check(p.Floor==42);p.Next(85,70);p.Next(84,75);Check(!p.Full);
   p.Next(84,80);Check(p.Full);p.Next(75,85);p.Next(72,90);Check(p.Full);p.Next(72,95);Check(!p.Full);
   p.Next(95,100);Check(p.Full);p.Reset();
   p.Next(90,0);Check(p.Floor==42);p.Next(90,5);p.Next(90,10);Check(!p.Full);p.Next(90,15);Check(p.Full);
   p.Reset();p.Next(89,0);p.Next(62,5);p.Next(60,10);p.Next(60,15);Check(p.Floor==39);
   for(int i=20;i<=60;i+=5)p.Next(61,i);Check(p.Floor==0);
   Console.WriteLine(n+" policy checks passed.");
   if(Array.IndexOf(args,"--sensor")>=0) Console.WriteLine("Core Temp (C): "+new Sensor().Read(0));
 }
}
