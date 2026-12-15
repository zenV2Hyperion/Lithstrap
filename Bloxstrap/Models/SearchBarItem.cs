using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Bloxstrap.Models
{
    public class SearchBarItem
    {
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>
        /// Title of the page the setting lives on. Kept separate so the dropdown
        /// can tell two identically named settings apart.
        /// </summary>
        public string PageName { get; set; } = string.Empty;

        public Type PageType { get; set; } = null!;

        public override string ToString() => $"{DisplayName} — {PageName}";
    }
}
