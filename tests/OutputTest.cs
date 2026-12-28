using System;
using Handheld;

class OutputTest {
    static int Main() {
        string[] expected = { "REMOTE_OUTPUT", null, "UNVERIFIED_OUTPUT", null,
            "UNVERIFIED_OUTPUT", null, "UNVERIFIED_OUTPUT", "UNVERIFIED_OUTPUT",
            "UNVERIFIED_OUTPUT", "UNVERIFIED_OUTPUT", "UNVERIFIED_OUTPUT" };
        for (uint i = 0; i < expected.Length; i++) {
            if (Monitor.FormStatus(19, i) != expected[i]) return 1;
            if (Monitor.FormStatus(0, i) != "UNVERIFIED_OUTPUT") return 2;
        }
        if (Monitor.FormStatus(19, uint.MaxValue) != "UNVERIFIED_OUTPUT") return 3;
        Console.WriteLine("23 output classification checks passed.");
        string[] ids={"A","A","A"};
        string[] forms={"REMOTE_OUTPUT","REMOTE_OUTPUT","REMOTE_OUTPUT"};
        const string ok=Monitor.RemoteConfirmed;
        if(Monitor.RemoteStatus(2,0,"A",ids,forms,null)!=ok ||
           Monitor.RemoteStatus(2,0,"A",ids,forms,"A")!=ok ||
           Monitor.RemoteStatus(2,0,"A",ids,forms,"B")!="ROUTE_CHANGED" ||
           Monitor.RemoteStatus(2,0,null,ids,forms,null)==ok ||
           Monitor.RemoteStatus(2,0,"B",ids,forms,null)==ok ||
           Monitor.RemoteStatus(2,4,"A",ids,forms,null)==ok ||
           Monitor.RemoteStatus(0,0,"A",ids,forms,null)==ok ||
           Monitor.RemoteStatus(-1,-1,"A",ids,forms,null)==ok) return 4;
        for(int i=0;i<3;i++){
            ids[i]="B";
            if(Monitor.RemoteStatus(2,0,"A",ids,forms,null)==ok) return 5;
            ids[i]="A";
            foreach(string form in new string[]{null,"UNVERIFIED_OUTPUT"}){
                forms[i]=form;
                if(Monitor.RemoteStatus(2,0,"A",ids,forms,null)==ok) return 6;
            }
            forms[i]="REMOTE_OUTPUT";
        }
        Console.WriteLine("17 attended RDP checks passed.");
        return 0;
    }
}
