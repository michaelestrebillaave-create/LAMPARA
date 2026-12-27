using UnityEngine;

namespace Lampara.Glossary
{
    /// <summary>
    /// One glossary model on its own (Resources/Glossary/Models/&lt;key&gt;), so the book can load a single character
    /// instead of every model at once. GlossaryModelLibrary names the key; loading this asset loads only its model.
    /// </summary>
    public class GlossaryModelRef : ScriptableObject
    {
        public GameObject model;
    }
}
