using System.Collections.Generic;
using UnityEngine;
using C2M2;
using C2M2.Simulation;
using C2M2.NeuronalDynamics.Simulation;
using UnityEngine.UI;
using TMPro;
using System;

public class SynapseManager : NDInteractablesManager<Synapse>
{
    public GameObject synapsePrefab;
    public GameObject arrowPrefab;
    public float placementTimestamp;
    public Synapse synapseInProgress = null; //Contains presynapse when a presynapse has been placed but no post synapse
    public List<(Synapse, Synapse)> synapses = new List<(Synapse, Synapse)>(); //pre (Item1) and post (Item2) synapses
    public readonly object synapseLock = new object();

    /// <summary>
    /// Returns a thread-safe snapshot of the synapses list for iteration on the solver thread
    /// </summary>
    public List<(Synapse, Synapse)> GetSynapsesSnapshot()
    {
        lock (synapseLock)
        {
            return new List<(Synapse, Synapse)>(synapses);
        }
    }

    public override GameObject IdentifyBuildPrefab(NDSimulation sim, int index)
    {
        if (synapsePrefab == null)
        {
            Debug.LogError("No Synapse prefab found");
            return null;
        }
        else return synapsePrefab;
    }

    private void OnDestroy()
    {
        if (GameManager.isQuitting) return;

        lock (synapseLock)
        {
            foreach ((Synapse, Synapse) synapsePair in synapses)
            {
                Destroy(synapsePair.Item1);
                Destroy(synapsePair.Item2);
            }
            synapses.Clear();
        }
    }
    
    // Returns the synapse object corresponding to the currently selected synapse 
    public  Synapse FindSelectedSyn(Synapse syn)
    {
        for (int i=0; i<synapses.Count; i++)
        {
            if (synapses[i].Item1.FocusVert == syn.FocusVert && synapses[i].Item1.simulation.Neuron == syn.simulation.Neuron)
            {
                return synapses[i].Item1;
            }
            else if (synapses[i].Item2.FocusVert == syn.FocusVert && synapses[i].Item2.simulation.Neuron == syn.simulation.Neuron)
            {
                return synapses[i].Item2;
            }
        }
        return null;
    }

    private static double ComputeInitialActivationTime(Synapse syn)
    {
        return double.NegativeInfinity;
    }

    /// <summary>
    /// Handles synapse placement
    /// </summary>
    /// <param name="placedSynapse"></param>
    public void SynapticPlacement(Synapse placedSynapse)
    {
        if (synapseInProgress == null) // Pre Synapse
        {
            //Synapse prePlaced = placedSynapse.Clone();
            placedSynapse.SetPrePlace();
            placedSynapse.ActivationTime = ComputeInitialActivationTime(placedSynapse);
            synapseInProgress = placedSynapse;
            placementTimestamp = Time.time;
        }
        else // Post Synapse
        {
            //Synapse postPlaced = placedSynapse.Clone();
            placedSynapse.ActivationTime = synapseInProgress.ActivationTime; // keep the pair consistent
            lock (synapseLock)
            {
                synapses.Add((synapseInProgress, placedSynapse));
            }
            PrePlaceCheck(synapseInProgress);
            synapseInProgress = null;

            PlaceArrow();
        }
    }

    public List<(Synapse, Synapse)> FindSynapsePair(Synapse syn)
    {
        List<(Synapse, Synapse)> syns = new List<(Synapse, Synapse)>();
        if (synapses.Count != 0) 
        {
            for (int i = 0; i < synapses.Count; i++)
            {
                if (synapses[i].Item1 == syn || synapses[i].Item2 == syn)
                {
                    syns.Add((synapses[i].Item1, synapses[i].Item2));
                }
            }
            return syns;
        }
        else return null;
    }

    public bool DeleteSyn(Synapse syn)
    {
        var pairs = FindSynapsePair(syn);
        if (pairs != null)
        {
            foreach ((Synapse, Synapse) pair in pairs)
            {
                pair.Item1.currentIsyn.TryRemove(pair.Item2, out _);
                
                Destroy(pair.Item1.gameObject);
                Destroy(pair.Item2.gameObject);
                lock (synapseLock)
                {
                    synapses.Remove(pair);
                }
            }
            return true;
        }
        else
        {
            if (syn != null)
            {
                Destroy(syn.gameObject);
            }
            return false;
        }
    }

    // Handles assignment of PrePlaceMaterial on Synapses that don't yet have an endpoint
    public bool PrePlaceCheck(Synapse syn)
    {
        var pairs = FindSynapsePair(syn);
        if (pairs == null)
        {
            syn.SetPrePlace();
            return true;
        }
        else
        {
            foreach ((Synapse, Synapse) pair in pairs)
            {
                pair.Item1.SetToModeMaterial();
                pair.Item2.SetToModeMaterial();
            }
        }
        return false;
    }

    public bool ChangeModel(Synapse syn, ISynapseModel model)
    {
        if (FindSynapsePair(syn) != null)
        {
            foreach ((Synapse, Synapse) pair in (FindSynapsePair(syn)))
            {
                pair.Item1.SwitchModel(model);
                pair.Item2.SwitchModel(model);
            }
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Re-creates a saved (pre, post) pair and its arrow
    /// </summary>
    public void RestorePair(Synapse pre, Synapse post)
    {
        pre.ActivationTime = post.ActivationTime = ComputeInitialActivationTime(pre);
        lock (synapseLock)
        {
            synapses.Add((pre, post));
        }
        PrePlaceCheck(pre);
        PlaceArrow();
    }

    /// <summary>
    /// This creates an arrow prefab that points the pre-synapse to the post-synapse
    /// </summary>
    private void PlaceArrow()
    {
        GameObject arrowHead;
        Transform preSynapse = synapses[synapses.Count - 1].Item1.transform;
        Transform postSynapse = synapses[synapses.Count - 1].Item2.transform;

        Synapse pre = synapses[synapses.Count - 1].Item1;
        Synapse post = synapses[synapses.Count - 1].Item2;

        // Create a new arrow in 3D space
        arrowHead = Instantiate(arrowPrefab, new Vector3(0, 0, 0), Quaternion.identity) as GameObject;

        ArrowUpdate arrowUpdate = arrowHead.GetComponent<ArrowUpdate>();
        // Add the method to update arrows when user moves the neurons
        arrowUpdate.preSynapse = preSynapse;
        arrowUpdate.postSynapse = postSynapse;
        // Assign current synapses to fields of ArrowUpdate to ensure color changes with synapse model
        arrowUpdate.pre = pre;
        arrowUpdate.post = post;
    }

    /// <summary>
    /// Ensures that no synapse is placed too near to another synapse
    /// </summary>
    override public bool VertexAvailable(NDSimulation sim, int index)
    {
        // minimum distance between synapses
        float distanceBetweenSynapses = sim.AverageDendriteRadius * 2;
        foreach ((Synapse,Synapse) syns in synapses)
        {
            if (syns.Item1.simulation == sim)
            {
                int focusVert = syns.Item1.FocusVert;
                float dist = (sim.Verts1D[focusVert] - sim.Verts1D[index]).magnitude;
                if (dist < distanceBetweenSynapses)
                {
                    Debug.LogWarning("Synapse too close to synapse located on vert [" + focusVert + "].");
                    return false;
                }
            }
            if (syns.Item2.simulation == sim)
            {
                int focusVert = syns.Item2.FocusVert;
                float dist = (sim.Verts1D[focusVert] - sim.Verts1D[index]).magnitude;
                if (dist < distanceBetweenSynapses)
                {
                    Debug.LogWarning("Synapse too close to synapse located on vert [" + focusVert + "].");
                    return false;
                }
            }
        }
        return true;
    }
}
