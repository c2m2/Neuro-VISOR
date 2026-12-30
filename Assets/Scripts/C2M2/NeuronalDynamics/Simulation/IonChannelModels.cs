using System;
using System.Collections.Generic;
using Vector = MathNet.Numerics.LinearAlgebra.Vector<double>;
using MathNet.Numerics.LinearAlgebra;

namespace C2M2.NeuronalDynamics.Simulation
{
    /// <summary>
    /// This file consists of the channels for each Ion Channel. The equations follow the class architecture listed in IonChannels.cs
    /// </summary>
    public static class IonChannelModels
    {
        /// <summary>
        /// Potassium Channel
        /// gK = 5.0e1, eK = -90e-3
        /// Rate equations taken from Pospischil et al., 2008
        /// </summary>
        /// <summary>
        /// [V] threshold voltage for the sodium and potassium rate functions
        /// </summary>
        private static readonly double Vt = -50.0 * 1.0E-3;

        /// <summary>
        /// Every available channel. Sodium, potassium and leak are active; the others start switched off.
        /// </summary>
        public static List<IonChannel> All(int nodeCount)
        {
            var channels = new List<IonChannel>
            {
                PotassiumChannel(nodeCount), SodiumChannel(nodeCount), LeakageChannel(nodeCount),
                CalciumChannel(nodeCount), LowThresholdCalciumChannel(nodeCount), SlowPotassiumChannel(nodeCount)
            };
            for (int i = 3; i < channels.Count; i++) channels[i].Deactivate();
            return channels;
        }

        public static IonChannel PotassiumChannel(int nodeCount)
        {
            var channel = new IonChannel("Potassium Channel", 6.0 * 1.0E1, -90.0 * 1.0E-3);
            channel.AddGatingVariable(new GatingVariable("n", an, bn, 4, 0.0009648121738618698, nodeCount));
            return channel;
        }

        public static IonChannel SodiumChannel(int nodeCount)
        {
            var channel = new IonChannel("Sodium Channel", 56.0 * 1.0E1, 50.0 * 1.0E-3);
            channel.AddGatingVariable(new GatingVariable("m", am, bm, 3, 0.00016423459289788037, nodeCount));
            channel.AddGatingVariable(new GatingVariable("h", ah, bh, 1, 0.999975419740687, nodeCount));
            return channel;
        }

        public static IonChannel LeakageChannel(int nodeCount)
        {
            return new IonChannel("Leakage Channel", 0.1 * 1.0E1, -70.0 * 1.0E-3);
        }

        public static IonChannel CalciumChannel(int nodeCount)
        {
            double gca = 0.0001 * 1.0E4;
            /// <summary>
            /// [V] calcium reversal potential
            /// </summary>
            double eca = 120.0 * 1.0E-3;

            IonChannel calciumChannel = new IonChannel("Calcium Channel", gca, eca);
            /// <summary>
            /// This is \f$\alpha_q\f$ rate function, the rate functions take the form of
            /// αq = 0.055(−27 − V) / exp[(−27 − V )/3.8] − 1
            /// </summary>
            /// <param name="voltage"></param> this is the input voltage
            /// <returns>alpha_q</returns> this function returns the rate at the given voltage
            Func<Vector, Vector> alpha_q = voltage =>
            {
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);
                return (1.0E3) * (0.055) * (27.0 - Vin) / (((-27.0 - Vin) / 3.8).PointwiseExp() - 1.0);
            };
            /// <summary>
            /// This is \f$\beta_q\f$ rate function, the rate functions take the form of
            /// βq = 0.94 exp[(−75 − V) / 17]
            /// </summary>
            /// <param name="voltage"></param> this is the input voltage
            /// <returns>beta_q</returns> this function returns the rate at the given voltage
            Func<Vector, Vector> beta_q = voltage =>
            {
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);
                return (1.0E3) * (0.94) * (((-75.0 - Vin) / 17.0).PointwiseExp());
            };
            /// <summary>
            /// This is \f$\alpha_r\f$ rate function, the rate functions take the form of
            /// αr = 0.000457 exp[(−13 − V )/50]
            /// </summary>
            /// <param name="voltage"></param> this is the input voltage
            /// <returns>alpha_r</returns> this function returns the rate at the given voltage
            Func<Vector, Vector> alpha_r = voltage =>
            {
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);
                return (1.0E3) * (0.000457) * (((-13.0 - Vin) / 50.0).PointwiseExp());
            };
            /// <summary>
            /// This is \f$\beta_r\f$ rate function, the rate functions take the form of
            /// βr = 0.0065 / exp[(−15 − V )/28] + 1
            /// </summary>
            /// <param name="voltage"></param> this is the input voltage
            /// <returns>beta_r</returns> this function returns the rate at the given voltage
            Func<Vector, Vector> beta_r = voltage =>
            {
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);
                return (1.0E3) * (0.0065) / (((-15.0 - Vin) / 28.0).PointwiseExp() + 1.0);
            };
            /// Format for returning gating variables
            /// new GatingVariable("variable name", alpha_function, beta_function, exponenet, initial probability, nodeCount)
            calciumChannel.AddGatingVariable(
                new GatingVariable("q", alpha_q, beta_q, 2, 0.0, nodeCount)
            );
            calciumChannel.AddGatingVariable(
                new GatingVariable("r", alpha_r, beta_r, 1, 0.0, nodeCount)
            );

            return calciumChannel;
        }

        /// <summary>
        /// Slow Potassium Channel
        ///   p∞(V) = 1 / [1 + exp(-(V+35)/10)]
        ///   τp(V) = τmax / [3.3 * exp((V+35)/20) + exp(-(V+35)/20)]
        ///   dp/dt = ( p∞(V) - p ) / τp(V)
        /// We use alpha_p(V) = p∞(V/)τp(V), beta_p(V) = [1 - p∞(V)]/τp(V).
        /// Default gM = 0.004 mS/cm² = 0.004 * 10 = 0.04 S/m², τmax = 4.0 s
        /// </summary>
        public static IonChannel SlowPotassiumChannel(int nodeCount)
        {
            // [S/m²] slow sotassium conductance
            double gM   = 7.5E-5 * 1.0E4;
            /// <summary>
            /// [V] slow potassium reversal potential
            /// </summary>
            double eK   = -90.0 * 1.0E-3;
            /// <summary>
            /// [S] maximum time constant, tmax, for the p-gate.
            /// </summary>
            double tMax = .400;

            IonChannel slowKChannel = new IonChannel("Slow Potassium Channel", gM, eK);

            // alpha_p(V) = p∞(V) / τp(V)
            Func<Vector, Vector> alpha_p = voltage =>
            {
                // Convert voltage from [V] to [mV]
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);

                // Compute steady-state value p∞(V)
                Vector pInf = 1.0 / (1.0 + (-(Vin + 35) / 10).PointwiseExp());

                // Compute time constant τp(V)
                Vector tauP = tMax / (3.3 * ((Vin + 35) / 20).PointwiseExp() + (-(Vin + 35) / 20).PointwiseExp());

                // Return alpha_p(V) = p∞(V) / τp(V)
                return pInf.PointwiseDivide(tauP);
            };

            // Define beta_p(V) = [1 - p∞(V)] / τp(V)
            Func<Vector, Vector> beta_p = voltage =>
            {
                // Convert voltage from [V] to [mV]
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);

                // Compute steady-state value p∞(V)
                Vector pInf = 1.0 / (1.0 + (-(Vin + 35) / 10).PointwiseExp());

                // Compute time constant τp(V)
                Vector tauP = tMax / (3.3 * ((Vin + 35) / 20).PointwiseExp() + (-(Vin + 35) / 20).PointwiseExp());

                // Return beta_p(V) = [1 - p∞(V)] / τp(V)
                return (1 - pInf).PointwiseDivide(tauP);
            };

            // Add the gating variable 'p' with exponent = 1 and initial probability 0.0
            // To do: set initial probabilities through numerical means
            slowKChannel.AddGatingVariable(
                new GatingVariable("p", alpha_p, beta_p, 1, 0.0, nodeCount)
            );

            return slowKChannel;
        }

        /// <summary>
        /// Low Threshold Calcium Channel (IT):
        /// 
        /// IT = gT * [ s∞(V) ]^2 * u * (V - Eca)
        ///
        ///   s∞(V) = 1 / [1 + exp(-(V + Vx + 57)/6.2)]
        ///   u∞(V) = 1 / [1 + exp((V + Vx + 81)/4)]
        ///   τu(V) = [ 30.8 + 211.4 + exp((V + Vx + 113.2)/5) ]
        ///            / [ 3.7 * (1 + exp((V + Vx + 84)/3.2)) ]
        /// 
        /// The activation s∞(V) is "instantaneous," so we do not create
        /// a separate gating variable for s. Instead, we define only
        /// the inactivation gating variable "u" with alpha_u/beta_u
        /// so that  du/dt = [u∞(V) - u]/τu(V).
        /// 
        /// Vx is a uniform shift of the voltage dependence, e.g. +2 mV.
        /// </summary>
        public static IonChannel LowThresholdCalciumChannel(int nodeCount)
        {
            // [S/m²] Low Threshold Calcium Conductance
            double gT = 0.0004 * 1.0E4;       
            // Reversal potential for Ca²⁺ in volts
            double eCa = 120.0 * 1.0E-3;   
            // Voltage shift (in mV)
            double Vx = 2.0;

            // Create the IonChannel object with name, conductance, and reversal potential
            IonChannel lowTCalciumChannel = new IonChannel("Low Threshold Calcium Channel", gT, eCa);

            Func<Vector, Vector> alpha_u = voltage =>
            {
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin); // Convert voltage from [V] to [mV]

                // Compute u∞(V)
                Vector uInf = 1.0 / (1.0 + ((Vin + Vx + 81.0) / 4.0).PointwiseExp());
                // Compute τu(V)
                Vector tauU = (30.8 + 211.4 + ((Vin + Vx + 113.2) / 5.0).PointwiseExp())
                            .PointwiseDivide(3.7 * (1.0 + ((Vin + Vx + 84.0) / 3.2).PointwiseExp()));
                // Return alpha_u(V) = u∞(V) / τu(V)
                return uInf.PointwiseDivide(tauU);
            };

            Func<Vector, Vector> beta_u = voltage =>
            {
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);

                Vector uInf = 1.0 / (1.0 + ((Vin + Vx + 81.0) / 4.0).PointwiseExp());
                Vector tauU = (30.8 + 211.4 + ((Vin + Vx + 113.2) / 5.0).PointwiseExp())
                            .PointwiseDivide(3.7 * (1.0 + ((Vin + Vx + 84.0) / 3.2).PointwiseExp()));
                // Return beta_u(V) = [1 - u∞(V)] / τu(V)
                return (1.0 - uInf).PointwiseDivide(tauU);
            };


            // Define an instantaneous gating variable "s" that represents s∞(V).
            // For example, we assume:
            //   s∞(V) = 1 / (1 + exp(-(Vin + Vx + 50)/10))
            // This function is computed directly from voltage.
            Func<Vector, Vector> sInf = voltage =>
            {
                var Vin = voltage.Clone();
                Vin.Multiply(1.0E3, Vin);
                return 1.0 / (1.0 + (-(Vin + Vx + 57.0) / 6.2).PointwiseExp());
            };

            // Add the gating variable "u" with exponent 1 and initial probability 0.0
            lowTCalciumChannel.AddGatingVariable(
                new GatingVariable("u", alpha_u, beta_u, 1, 0.0, nodeCount)
            );

            // Create the instantaneous gating variable "s" with exponent 1.
            // The instantaneous variable is set via "true" as the last parameter passed
            lowTCalciumChannel.AddGatingVariable(
                new GatingVariable("s", sInf, null, 1, 0.0, nodeCount, true)
            );

            return lowTCalciumChannel;
        }

        /// <summary>
        /// This is \f$\alpha_n\f$ rate function, the rate functions take the form of
        /// \f[
        /// \frac{a_p(V-B_p)}{\exp(\frac{V-B_p}{C_p})-D_p}
        /// \f]
        /// the constants \f$a_p,B_p,C_p,D_p\f$ are manually coded in for this version of the simulation\n
        /// TODO: come up with an implementation where the user can enter in their own parameters (Yale Neuron has this capability)
        /// </summary>
        /// <param name="V"></param> this is the input voltage
        /// <returns>an</returns> this function returns the rate at the given voltage
        private static Vector an(Vector V)
        {
            var V_arr = Vector.Build.DenseOfVector(V);
            V_arr.Multiply(1.0E3, V_arr);
            double Vt_scaled = 1.0E3 * Vt;

            var d_alpha = V_arr - Vt_scaled - 15.0;
            var alpha = Vector.Build.Dense(V.Count);

            for (int i = 0; i < V.Count; i++)
            {
                double da = d_alpha[i];

                /// L'hospital's rule for limit form when da is close to 0, 
                /// this is to avoid numerical instability and NaN values
                if (System.Math.Abs(da) < 1.0E-6)
                {
                    // limit form
                    alpha[i] = 1.0E3 * -0.032 /
                            ((-1.0 / 5.0) * System.Math.Exp(-da / 5.0));
                }
                else
                {
                    alpha[i] = 1.0E3 * -0.032 * da /
                            (System.Math.Exp(-da / 5.0) - 1.0);
                }
            }

            return alpha;
        }
        /// <summary>
        /// This is \f$\beta_n\f$ rate function, the rate functions take the form of
        /// \f[
        /// \frac{a_p(V-B_p)}{\exp(\frac{V-B_p}{C_p})-D_p}
        /// \f]
        /// the constants \f$a_p,B_p,C_p,D_p\f$ are manually coded in for this version of the simulation\n
        /// TODO: come up with an implementation where the user can enter in their own parameters (Yale Neuron has this capability)
        /// </summary>
        /// <param name="V"></param> this is the input voltage
        /// <returns>bn</returns> this function returns the rate at the given voltage
        private static Vector bn(Vector V)
        {
            Vector Vin = Vector.Build.DenseOfVector(V);
            Vin.Multiply(1.0E3, Vin);
            return (1.0E3) * (0.5) * ((10.0 - Vin + 1.0E3 * Vt) / 40.0).PointwiseExp();
        }
        /// <summary>
        /// This is \f$\alpha_m\f$ rate function, the rate functions take the form of
        /// \f[
        /// \frac{a_p(V-B_p)}{\exp(\frac{V-B_p}{C_p})-D_p}
        /// \f]
        /// the constants \f$a_p,B_p,C_p,D_p\f$ are manually coded in for this version of the simulation\n
        /// TODO: come up with an implementation where the user can enter in their own parameters (Yale Neuron has this capability)
        /// </summary>
        /// <param name="V"></param> this is the input voltage
        /// <returns>am</returns> this function returns the rate at the given voltage
        private static Vector am(Vector V)
        {
            var V_arr = Vector.Build.DenseOfVector(V);
            V_arr.Multiply(1.0E3, V_arr);
            double Vt_scaled = 1.0E3 * Vt;

            var d_alpha = V_arr - Vt_scaled - 13.0;

            var alpha = Vector.Build.Dense(V.Count);

            for (int i = 0; i < V.Count; i++)
            {
                double da = d_alpha[i];

                /// L'hospital's rule for limit form when da is close to 0, 
                /// this is to avoid numerical instability and NaN values
                if (System.Math.Abs(da) < 1.0E-6)
                {
                    // limit form
                    alpha[i] = -1.0E3 * 0.32 /
                            ((-1.0 / 4.0) * System.Math.Exp(-da / 4.0));
                }
                else
                {
                    alpha[i] = -1e3 * 0.32 * da /
                            (System.Math.Exp(-da / 4.0) - 1.0);
                }
            }

            return alpha;
        }
        /// <summary>
        /// This is \f$\beta_m\f$ rate function, the rate functions take the form of
        /// \f[
        /// \frac{a_p(V-B_p)}{\exp(\frac{V-B_p}{C_p})-D_p}
        /// \f]
        /// the constants \f$a_p,B_p,C_p,D_p\f$ are manually coded in for this version of the simulation\n
        /// TODO: come up with an implementation where the user can enter in their own parameters (Yale Neuron has this capability)
        /// </summary>
        /// <param name="V"></param> this is the input voltage
        /// <returns>bm</returns> this function returns the rate at the given voltage
        private static Vector bm(Vector V)
        {
            var V_arr = Vector.Build.DenseOfVector(V);
            V_arr.Multiply(1.0E3, V_arr);
            double Vt_scaled = 1.0E3 * Vt;

            var d_beta = V_arr - Vt_scaled - 40.0;

            var beta = Vector.Build.Dense(V.Count);

            for (int i = 0; i < V.Count; i++)
            {
                double db = d_beta[i];

                /// L'hospital's rule for limit form when da is close to 0, 
                /// this is to avoid numerical instability and NaN values
                if (System.Math.Abs(db) < 1.0E-6)
                {
                    // limit form
                    beta[i] = 1.0E3 * 0.28 /
                            ((1.0 / 5.0) * System.Math.Exp(db / 5.0));
                }
                else
                {
                    beta[i] = 1.0E3 * 0.28 * db /
                            (System.Math.Exp(db / 5.0) - 1.0);
                }
            }

            return beta;
        }
        /// <summary>
        /// This is \f$\alpha_h\f$ rate function, the rate functions take the form of
        /// \f[
        /// \frac{a_p(V-B_p)}{\exp(\frac{V-B_p}{C_p})-D_p}
        /// \f]
        /// the constants \f$a_p,B_p,C_p,D_p\f$ are manually coded in for this version of the simulation\n
        /// TODO: come up with an implementation where the user can enter in their own parameters (Yale Neuron has this capability)
        /// </summary>
        /// <param name="V"></param> this is the input voltage
        /// <returns>ah</returns> this function returns the rate at the given voltage
        private static Vector ah(Vector V)
        {
            Vector Vin = Vector.Build.DenseOfVector(V);
            Vin.Multiply(1.0E3, Vin);
            return (1.0E3) * (0.128) * ((17.0 - Vin + 1.0E3 * Vt) / 18.0).PointwiseExp();
        }
        /// <summary>
        /// This is \f$\beta_h\f$ rate function, the rate functions take the form of
        /// \f[
        /// \frac{a_p(V-B_p)}{\exp(\frac{V-B_p}{C_p})-D_p}
        /// \f]
        /// the constants \f$a_p,B_p,C_p,D_p\f$ are manually coded in for this version of the simulation\n
        /// TODO: come up with an implementation where the user can enter in their own parameters (Yale Neuron has this capability)
        /// </summary>
        /// <param name="V"></param> this is the input voltage
        /// <returns>bh</returns> this function returns the rate at the given voltage
        private static Vector bh(Vector V)
        {
            Vector Vin = Vector.Build.DenseOfVector(V);
            Vin.Multiply(1.0E3, Vin);
            return (1.0E3) * 4.0 / (((40.0 - Vin + 1.0E3 * Vt) / 5.0).PointwiseExp() + 1.0);
        }
    }
}