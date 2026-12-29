using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DEngine;

namespace FactionsGame
{
    /// <summary>
    /// Provides pathing considering unit-occupied grid refs and path-occupied grid refs.
    /// Should take in all path requests from RTSActors and consider other unit's paths before returning a result.
    /// 
    /// Works with the engine's TileGrid and AStarPathNode to perform search tasks
    /// </summary>
    public class PathMarshal : GameComponent
    {
        protected FactionsGame engine;
        
        // Grid squares are indexed based off the Engine's TileGrid.
        protected bool[,] occupancyGrid; // Grid squares occupied with no intention to move
        protected int[,] pathOccupancyGrid; // Grid squares that currently form part of a unit's movement path.
        protected bool considerOccupied = true;
        protected bool considerPathOccupied = true;


        #region Public Properties
        public bool ConsiderPathOccupied
        {
            get
            {
                return considerPathOccupied;
            }
            set
            {
                considerPathOccupied = value;
            }
        }
        public bool ConsiderOccupied
        {
            get
            {
                return considerOccupied;
            }
            set
            {
                considerOccupied = value;
            }
        }
        public int[,] PathOccupancyGrid
        {
            get
            {
                return pathOccupancyGrid;
            }
        }
        public bool[,] OccupancyGrid
        {
            get
            {
                return occupancyGrid;
            }
        }
        #endregion



        #region Constructor
        public PathMarshal(FactionsGame game)
            : base(game)
        {
            engine = game;
        }
        #endregion



        #region Initialize
        /// <summary>
        /// Populate occupancy grids from the current level's actors.
        /// Assumes level is loaded.
        /// </summary>
        public override void Initialize()
        {
            if (engine.CurrentLevel != null)
            {
                int x, y;
                x = engine.CurrentLevel.Width;
                y = engine.CurrentLevel.Height;
                occupancyGrid = new bool[x, y];
                pathOccupancyGrid = new int[x, y];

                foreach (Actor a in engine.CurrentLevel.Actors)
                {
                    if (a is RTSActor)
                    {
                        RTSActor rtsActor = (RTSActor)a;
                        occupancyGrid[(int)rtsActor.CurrentLocation.X, (int)rtsActor.CurrentLocation.Y] = true;
                    }
                }
            }
        }
        #endregion


        // A* search function
        #region DoSearch
        const int MaxExpandedNodes = 4000;

        /// <summary>
        /// A* search over the tile grid. Solid and occupied tiles are blocked;
        /// tiles used by other paths only cost a bit more.
        /// Returns the path goal-first, without the start tile. If the goal cannot be
        /// reached, returns the path to the closest reachable tile.
        /// </summary>
        public Collection<AStarPathNode> DoSearch(GridReference start, GridReference goal)
        {
            Collection<AStarPathNode> resultPath = new Collection<AStarPathNode>();
            int width = occupancyGrid.GetLength(0);

            List<AStarPathNode> openList = new List<AStarPathNode>();
            Dictionary<int, int> bestCost = new Dictionary<int, int>();
            HashSet<int> closed = new HashSet<int>();

            AStarPathNode startNode = new AStarPathNode();
            startNode.Position = start;
            startNode.Heuristic = Estimate(start, goal);
            openList.Add(startNode);
            bestCost[start.Y * width + start.X] = 0;

            AStarPathNode closest = startNode;

            while (openList.Count > 0 && closed.Count < MaxExpandedNodes)
            {
                // Lowest total cost (replace with a binary heap on big maps)
                int best = 0;
                for (int i = 1; i < openList.Count; i++)
                {
                    if (openList[i].TotalCost() < openList[best].TotalCost())
                        best = i;
                }
                AStarPathNode node = openList[best];
                openList.RemoveAt(best);

                if (!closed.Add(node.Position.Y * width + node.Position.X))
                    continue;

                if (node.Heuristic < closest.Heuristic)
                    closest = node;

                if (node.Position == goal)
                    break;

                Tile tile = engine.TileExistenceCheckByGridRef(node.Position);
                if (tile == null)
                    continue;

                foreach (GridReference next in tile.AdjacentGridReferences())
                {
                    Tile nextTile = engine.TileExistenceCheckByGridRef(next);
                    if (nextTile == null || nextTile.Solid)
                        continue;

                    if (considerOccupied && occupancyGrid[next.X, next.Y])
                        continue;

                    int key = next.Y * width + next.X;
                    if (closed.Contains(key))
                        continue;

                    // 10 straight, 14 diagonal
                    bool diagonal = next.X != node.Position.X && next.Y != node.Position.Y;
                    int cost = node.PathLength + (diagonal ? 14 : 10);
                    if (considerPathOccupied && pathOccupancyGrid[next.X, next.Y] != 0)
                        cost += 5;

                    int known;
                    if (bestCost.TryGetValue(key, out known) && known <= cost)
                        continue;
                    bestCost[key] = cost;

                    AStarPathNode child = new AStarPathNode();
                    child.Position = next;
                    child.Predecessor = node;
                    child.PathLength = cost;
                    child.Heuristic = Estimate(next, goal);
                    openList.Add(child);
                }
            }

            // "closest" is the goal itself when it was reached
            for (AStarPathNode n = closest; n.Predecessor != null; n = n.Predecessor)
                resultPath.Add(n);

            return resultPath;
        }

        // Octile distance, matching the 10/14 step costs
        static int Estimate(GridReference a, GridReference b)
        {
            int dx = Math.Abs(a.X - b.X);
            int dy = Math.Abs(a.Y - b.Y);
            return 10 * Math.Max(dx, dy) + 4 * Math.Min(dx, dy);
        }
        #endregion

    }
}
