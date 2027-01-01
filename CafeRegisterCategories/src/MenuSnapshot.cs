using System;
using System.Collections.Generic;

namespace CafeRegisterCategories
{
        // Menu editing clones each MenuItem into the active dictionary. Track the actual
        // menu and item instances, as well as final prices, so same-count edits are detected.
        internal sealed class MenuSnapshot
        {
            internal object Menu;
            internal readonly List<Entry> Entries = new List<Entry>();
            internal sealed class Entry { internal object Key, Item, Price, Options; }
            internal bool Same(MenuSnapshot other)
            {
                if(other==null || !ReferenceEquals(Menu, other.Menu) || Entries.Count!=other.Entries.Count)return false;
                for(int i=0;i<Entries.Count;i++)
                {
                    var a=Entries[i];var b=other.Entries[i];
                    if(!Equals(a.Key,b.Key) || !ReferenceEquals(a.Item,b.Item) || !Equals(a.Price,b.Price) || !ReferenceEquals(a.Options,b.Options))return false;
                }
                return true;
            }
        }

}
