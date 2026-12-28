using System;

namespace TIFPDFCounter
{
	public enum ColorMode { Unknown, BW, Color };
	
	public class TPCFilePage
	{
		public TPCFilePage(TPCFile parent, int pageNumber, decimal width, decimal height, ColorMode colorMode)
		{
            ParentFile = parent;
            PageNumber = pageNumber;
            Width = width;
            Height = height;
            ColorMode = colorMode;
		}
		
        public TPCFile ParentFile { get; private set; }
        public int PageNumber { get; private set; }
        public decimal Width { get; private set; }
        public decimal Height { get; private set; }
        public ColorMode ColorMode { get; private set; }

        /// <summary>
        /// The page was counted, but has lost its record or some of its content, so it
        /// may be blank or incomplete.
        /// </summary>
        public bool Damaged { get; internal set; }

        /// <summary>
        /// For a damaged page, what is wrong with it and what MuPDF said while reading it,
        /// shortened for display.
        /// </summary>
        public string Messages { get; internal set; } = "";
	}
}
