using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System.Collections.Generic;

namespace Thsn.Plugins.Shared
{
    // Reads policy values from the Configuration table (TDD 7). Create one per plugin execution.
    public class ConfigReader
    {
        private readonly IOrganizationService _service;
        private readonly Dictionary<string, Entity> _rows = new Dictionary<string, Entity>();

        public ConfigReader(IOrganizationService systemService)
        {
            _service = systemService;
        }

        // Number settings live in Min Value.
        public decimal GetNumber(string key)
        {
            var value = Get(key).GetAttributeValue<decimal?>("thsn_minvalue");
            if (value == null) throw Missing(key, "Min Value");
            return value.Value;
        }

        // Text settings live in Text Value.
        public string GetText(string key)
        {
            var value = Get(key).GetAttributeValue<string>("thsn_textvalue");
            if (string.IsNullOrWhiteSpace(value)) throw Missing(key, "Text Value");
            return value.Trim();
        }
        public decimal GetMinNumber(string key)
        {
            var value =
                Get(key).GetAttributeValue<decimal?>("thsn_minvalue");

            if (value == null)
                throw Missing(key, "Min Value");

            return value.Value;
        }

        public decimal GetMaxNumber(string key)
        {
            var value =
                Get(key).GetAttributeValue<decimal?>("thsn_maxvalue");

            if (value == null)
                throw Missing(key, "Max Value");

            return value.Value;
        }
        private Entity Get(string key)
        {
            Entity row;
            if (_rows.TryGetValue(key, out row)) return row;   

            var query = new QueryExpression("thsn_configuration")
            {
                ColumnSet = new ColumnSet("thsn_minvalue", "thsn_maxvalue", "thsn_textvalue"),
                TopCount = 1
            };
            query.Criteria.AddCondition("thsn_configkey", ConditionOperator.Equal, key);
            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);   // active rows only

            var result = _service.RetrieveMultiple(query);
            if (result.Entities.Count == 0)
                throw new InvalidPluginExecutionException(
                    "Configuration setting " + key + " is missing. Please contact the administrator.");

            row = result.Entities[0];
            _rows[key] = row;
            return row;
        }

        private static InvalidPluginExecutionException Missing(string key, string column)
        {
            return new InvalidPluginExecutionException(
                "Configuration setting " + key + " has no " + column + ". Please contact the administrator.");
        }
    }
}

