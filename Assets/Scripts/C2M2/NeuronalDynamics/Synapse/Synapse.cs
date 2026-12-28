using C2M2;
using C2M2.NeuronalDynamics.Simulation;
using C2M2.NeuronalDynamics.UGX;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using UnityEngine;
public class Synapse : NDInteractables
{
    //Defines a List to be used as the list of available synaptic models
    static ISynapseModel[] modelArray = {new ModelNMDA(), new ModelGABA(), new ModelAMPA()};
    static LinkedList<ISynapseModel> modelList = new LinkedList<ISynapseModel>(modelArray);
    public LinkedListNode<ISynapseModel> currentModel = modelList.First;

    //Defines the material for the model
    public Material inhibitoryMat;
    public Material excitatoryMat;
    public Material prePlaceMat;
    public Material NMDAMat;
    public Material AMPAMat;
    public Material GABAMat;
    private static int nextId = 0;
    public int Id;
    private bool isBeingDestroyed = false;


    public double ActivationTime { get; set; }

    // public List<double> currentIsyn = new List<double>();
    public System.Collections.Concurrent.ConcurrentDictionary<Synapse, double> currentIsyn = new System.Collections.Concurrent.ConcurrentDictionary<Synapse, double>();


    //public double ts { get; set; } = 0;

    public Neuron.NodeData NodeData
    {
        get
        {
            if (simulation == null || simulation.Neuron == null || simulation.Neuron.nodes == null)
            {
                Debug.LogWarning("Synapse.NodeData: simulation, Neuron, or nodes is null");
                return null;
            }
            if (FocusVert < 0 || FocusVert >= simulation.Neuron.nodes.Count)
            {
                Debug.LogWarning("Synapse.NodeData: FocusVert " + FocusVert + " out of bounds (0.." + (simulation.Neuron.nodes.Count - 1) + ")");
                return null;
            }
            return simulation.Neuron.nodes[FocusVert];
        }
    }

    public SynapseManager SynapseManager
    {
        get
        {
            if (GameManager.instance == null || GameManager.instance.simulationManager == null)
                return null;
            return GameManager.instance.simulationManager.synapseManager;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.isQuitting) return;
        if (isBeingDestroyed) return;
        isBeingDestroyed = true;
        var manager = SynapseManager;
        if (manager == null) return;
        manager.DeleteSyn(manager.FindSelectedSyn(this));
    }
    
    // Creates a unique synapse instance
    public Synapse Clone()
    {
        Synapse other = (Synapse) this.MemberwiseClone();
        other.Id = Interlocked.Increment(ref nextId);
        // Re-resolve currentModel to avoid sharing the LinkedListNode reference
        other.currentModel = modelList.Find(currentModel.Value);
        return other;
    }
    public override void Place(int index)
    {
        transform.localPosition = FocusPos;
        float currentVisualizationScale = (float)simulation.VisualInflation;
        float radiusScalingValue = 3f * (float)NodeData.NodeRadius;
        float heightScalingValue = 1f * simulation.AverageDendriteRadius;
        float radiusLength = Math.Max(radiusScalingValue, heightScalingValue) * currentVisualizationScale;
        transform.localScale = new Vector3(radiusLength, radiusLength, radiusLength);
        SetToModeMaterial();
    }

    protected override void AddHitEventListeners()
    {
        HitEvent.OnHoldPress.AddListener((hit) => MonitorInput());
        HitEvent.OnEndPress.AddListener((hit) => CheckInput());
    }

    public void MonitorInput()
    {
        SynapseManager.HoldCount += Time.deltaTime;
        // If we've held the button long enough to destroy, color caps red until user releases button
        if (SynapseManager.HoldCount > SynapseManager.DestroyCount) SwitchMaterial(destroyMaterial);
    }
    
    private void CheckInput()
    {
        // Change model 
        if (SynapseManager.HoldCount >= SynapseManager.ChangeCount && SynapseManager.HoldCount <= SynapseManager.DestroyCount)
        {
            //Implements the circularly linked list
            // Take the next model before ChangeModel, which may already switch this synapse
            var next = currentModel.Next ?? modelList.First;
            SynapseManager.ChangeModel(SynapseManager.FindSelectedSyn(this), next.Value);
            currentModel = next;    // still needed for a synapse that is not yet paired
            Debug.Log("Current Model: " + currentModel.Value);
        }
        // Delete synapse
        else if (SynapseManager.HoldCount >= SynapseManager.DestroyCount)
        {
            SynapseManager.DeleteSyn(SynapseManager.FindSelectedSyn(this));        }
        // Place synapse 
        else if (GameManager.instance.simulationManager.FeatState == NDSimulationManager.FeatureState.Synapse)
        {
            SynapseManager.SynapticPlacement(this);
        }
        SynapseManager.HoldCount = 0;
    }

    public void SwitchModel(ISynapseModel model)
    {
        currentModel = modelList.Find(model);
        SetToModeMaterial();
    }

    public void SwitchModel(string modelName)
    {
        SwitchModel(modelArray.First(m => m.getModelName() == modelName));
    }

    public void SetPrePlace()
    {
        SwitchMaterial(prePlaceMat);
    }

    public void SetToModeMaterial()
    {
        if (currentModel.Value.isExcitatory()) { SwitchMaterial(excitatoryMat); }
        else { SwitchMaterial(inhibitoryMat); }
    }
}