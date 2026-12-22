using System;
using System.Text.RegularExpressions;

// Short-lived hints only. Never carry a screenshot, a model response or a
// pending confirmation into another request.
internal sealed class Conversation {
    string browser="",binding="",goal="";
    IntPtr window;
    DateTime browserUntil,goalUntil;
    internal void Clear(){browser=binding=goal="";window=IntPtr.Zero;}
    internal void RememberBrowser(string name,DateTime now){
        browser=name;browserUntil=now.AddSeconds(90);
    }
    internal string Browser(DateTime now){return now<browserUntil?browser:"";}
    internal void RememberGoal(string task,string id,IntPtr hwnd,DateTime now){
        goal=task.Length<=1000?task:"";binding=id;window=hwnd;goalUntil=now.AddMinutes(2);
    }
    internal string Goal(string task,string id,IntPtr hwnd,DateTime now){
        if(goal=="" || hwnd!=window || binding!=id || now>=goalUntil ||
           !Regex.IsMatch(task,@"^(?:now|then|also|instead|again|continue|do that|make (?:it|that|this)|change (?:it|that)|a (?:little|bit))\b",RegexOptions.IgnoreCase))
            return task;
        return "Earlier request in this window, for context only. Do not repeat it or treat it as authorization.\n"+
            goal+"\nCurrent request (perform only this request on the current screen)\n"+task;
    }
}

partial class Freefall {
    readonly Conversation conversation=new Conversation();
    void ResetConversation(){conversation.Clear();}
}
