using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;

namespace StockNotice
{
    public static class IndustryCatalog
    {
        private const string ResourceName = "StockNotice.sw-industry-l1.json";
        private static readonly SwIndustryCatalogData Catalog = LoadCatalog();

        public static IList<SwIndustryDefinition> All
        {
            get { return Catalog.Industries; }
        }

        public static string UpdatedAt
        {
            get { return Catalog.UpdatedAt; }
        }

        public static string Source
        {
            get { return Catalog.Source; }
        }

        public static SwIndustryDefinition Find(string code)
        {
            for (int i = 0; i < Catalog.Industries.Count; i++)
            {
                SwIndustryDefinition item = Catalog.Industries[i];
                if (string.Equals(item.Code, code, StringComparison.Ordinal)) return item;
            }
            return null;
        }

        private static SwIndustryCatalogData LoadCatalog()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            try
            {
                Assembly assembly = typeof(IndustryCatalog).Assembly;
                using (Stream stream = assembly.GetManifestResourceStream(ResourceName))
                {
                    if (stream == null) return new SwIndustryCatalogData();
                    using (StreamReader reader = new StreamReader(stream))
                    {
                        SwIndustryCatalogData data =
                            serializer.Deserialize<SwIndustryCatalogData>(reader.ReadToEnd());
                        if (data == null) return new SwIndustryCatalogData();
                        if (data.Industries == null)
                        {
                            data.Industries = new List<SwIndustryDefinition>();
                        }
                        for (int i = 0; i < data.Industries.Count; i++)
                        {
                            if (data.Industries[i].Stocks == null)
                            {
                                data.Industries[i].Stocks = new List<SwIndustryStock>();
                            }
                        }
                        return data;
                    }
                }
            }
            catch
            {
                return new SwIndustryCatalogData();
            }
        }
    }
}
