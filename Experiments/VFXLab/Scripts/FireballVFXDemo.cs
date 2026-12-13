using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace VFXLab
{
    public sealed class FireballVFXDemo : MonoBehaviour
    {
        [SerializeField] private FireballVFXController projectilePrefab;
        [SerializeField] private Transform launchPoint;
        [SerializeField] private Transform targetPoint;
        [SerializeField] private GameObject editModePreview;
        [SerializeField] private bool automatic = true;
        [SerializeField] private SkillVFXEffect[] skillPrefabs;
        private static readonly string[] Labels = { "Bola de fogo", "Ice Spike", "Arcane Bolt", "Escudo magico",
            "Impacto Rochoso", "Muralha de Pedra", "Raizes", "Passo Espectral", "Cataclismo Meteorico",
            "Tempestade de Estilhacos", "Raio da Ruptura", "Vortice Arcano", "Lanca de Espinhos",
            "Prisao de Gelo", "Dragao de Fogo", "Corrente Eletrica", "Campo Gravitacional" };
        private readonly List<GameObject> effects = new List<GameObject>();
        private int selected;
        private float nextShot;
        private float chargeStarted;
        private bool charging;
        private int shots;
        private bool showPanel = true;
        public int Shots => shots;
        public int Selected => selected;
        public int SpellCount => 1 + (skillPrefabs == null ? 0 : skillPrefabs.Length);
        public void SetAutomatic(bool value) { automatic = value; nextShot = Time.time + 0.5f; }

        public void SelectSpell(int index)
        {
            selected = Mathf.Clamp(index, 0, SpellCount - 1);
            charging = false;
            ClearEffects();
            nextShot = Time.time + 0.35f;
        }

        public void ClearEffects()
        {
            foreach (var effect in effects) if (effect != null) Destroy(effect);
            effects.Clear();
        }

        private void TrackEffect(GameObject effect)
        {
            effects.RemoveAll(item => item == null);
            if (effects.Count >= 12) { Destroy(effects[0]); effects.RemoveAt(0); }
            effects.Add(effect);
        }

        private void Start()
        {
            if (editModePreview != null) editModePreview.SetActive(false);
            nextShot = Time.time + 0.5f;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.aKey.wasPressedThisFrame) automatic = !automatic;
                if (keyboard.hKey.wasPressedThisFrame) showPanel = !showPanel;
                if (keyboard.leftArrowKey.wasPressedThisFrame) SelectSpell((selected + SpellCount - 1) % SpellCount);
                if (keyboard.rightArrowKey.wasPressedThisFrame) SelectSpell((selected + 1) % SpellCount);
                if (keyboard.spaceKey.wasPressedThisFrame)
                {
                    automatic = false;
                    charging = true;
                    chargeStarted = Time.time;
                }
                if (charging && keyboard.spaceKey.wasReleasedThisFrame)
                {
                    Fire(Mathf.Clamp01((Time.time - chargeStarted) / 1.2f));
                    charging = false;
                }
            }
            if (automatic && Time.time >= nextShot)
            {
                Fire(shots % 2 == 0 ? 0f : 1f);
                nextShot = Time.time + (selected == 0 ? 2.5f : skillPrefabs[selected - 1].Duration + 0.6f);
            }
        }

        public void Fire(float charge)
        {
            if (launchPoint == null || targetPoint == null) return;
            if (selected == 0)
            {
                if (projectilePrefab == null) return;
                var projectile = Instantiate(projectilePrefab, launchPoint.position, Quaternion.identity);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(projectile.gameObject, gameObject.scene);
                projectile.ImpactSpawned += TrackEffect;
                projectile.Launch(targetPoint.position - launchPoint.position, charge);
                TrackEffect(projectile.gameObject);
            }
            else
            {
                var effect = Instantiate(skillPrefabs[selected - 1]);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect.gameObject, gameObject.scene);
                effect.Begin(launchPoint.position, targetPoint.position - Vector3.right * 0.22f,
                    new Vector3(1.4f, 0.08f, 0f), charge);
                TrackEffect(effect.gameObject);
            }
            shots++;
        }

        private void OnGUI()
        {
            if (!showPanel)
            {
                if (GUI.Button(new Rect(20, 20, 160, 28), "Mostrar painel [H]")) showPanel = true;
                return;
            }
            GUILayout.BeginArea(new Rect(20, 20, 520, 390), GUI.skin.box);
            GUILayout.Label("MAGE PLAYGROUND / LABORATORIO DE MAGIAS");
            int choice = GUILayout.SelectionGrid(selected, Labels, 3, GUILayout.Height(180));
            if (choice != selected) SelectSpell(choice);
            GUILayout.Label("Selecionada: " + Labels[selected]);
            GUILayout.Label("Espaco: segurar para carregar; soltar para disparar");
            GUILayout.Label("Setas: trocar magia  /  A: alternar automatico");
            GUILayout.Label(automatic ? "Automatico: alterna normal / carregada" : "Manual");
            if (charging) GUILayout.Label("Carga: " + Mathf.RoundToInt(Mathf.Clamp01((Time.time - chargeStarted) / 1.2f) * 100f) + "%");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Normal")) { automatic = false; Fire(0f); }
            if (GUILayout.Button("Carregada")) { automatic = false; Fire(1f); }
            if (GUILayout.Button(automatic ? "Pausar auto" : "Automatico")) automatic = !automatic;
            if (GUILayout.Button("Limpar")) { automatic = false; ClearEffects(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Ocultar painel [H]")) showPanel = false;
            GUILayout.EndArea();
        }

        private void OnDestroy() => ClearEffects();
    }
}
