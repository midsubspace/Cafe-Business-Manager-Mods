using System;
using CafeCustomerControl;
foreach(var test in new[]{(0,2),(2,2),(20,20),(100,100),(500,500),(1000,500),(-50,2)}) { if(TrafficRules.Target(test.Item1)!=test.Item2)throw new Exception("Traffic bound"); Console.WriteLine("PASS "+test); }
