using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections.Generic;

public class AStarGridManager : MonoBehaviour
{
    public Tilemap walkableTilemap;
    public Tilemap unwalkableTilemap;

    private Node[,] grid;
    private int gridSizeX, gridSizeY;
    private Vector3Int gridOrigin;

    private Dictionary<(Vector3, Vector3), List<Vector3>> pathCache = new();  // Path caching
    private float pathUpdateCooldown = 0.5f;
    private float lastPathRequestTime = -Mathf.Infinity;

    void Awake()
    {
        if (walkableTilemap == null || unwalkableTilemap == null)
        {
            Debug.LogError("AStarGridManager: One or more tilemaps are not assigned!");
            return;
        }
        CreateGridFromTilemap();
    }

    public void CreateGridFromTilemap()
    {
        BoundsInt bounds = walkableTilemap.cellBounds;
        gridSizeX = bounds.size.x;
        gridSizeY = bounds.size.y;
        gridOrigin = bounds.min;
        grid = new Node[gridSizeX, gridSizeY];

        for (int x = 0; x < gridSizeX; x++)
        {
            for (int y = 0; y < gridSizeY; y++)
            {
                Vector3Int cellPos = new Vector3Int(gridOrigin.x + x, gridOrigin.y + y, 0);
                Vector3 worldPoint = walkableTilemap.GetCellCenterWorld(cellPos);
                bool walkable = walkableTilemap.HasTile(cellPos) && !unwalkableTilemap.HasTile(cellPos);
                grid[x, y] = new Node(walkable, worldPoint, x, y);
            }
        }

        Debug.Log($"AStarGridManager: Grid created with size {gridSizeX} x {gridSizeY} = {gridSizeX * gridSizeY} nodes.");
    }

    public Node NodeFromWorldPoint(Vector3 worldPosition)
    {
        Vector3Int cellPos = walkableTilemap.WorldToCell(worldPosition);
        int x = cellPos.x - gridOrigin.x;
        int y = cellPos.y - gridOrigin.y;

        return (x >= 0 && x < gridSizeX && y >= 0 && y < gridSizeY) ? grid[x, y] : null;
    }

    public List<Vector3> FindPath(Vector3 startPos, Vector3 targetPos)
    {
        if (Time.time - lastPathRequestTime < pathUpdateCooldown)
            return pathCache.ContainsKey((startPos, targetPos)) ? pathCache[(startPos, targetPos)] : null;

        lastPathRequestTime = Time.time;

        Node startNode = NodeFromWorldPoint(startPos);
        Node targetNode = NodeFromWorldPoint(targetPos);

        if (startNode == null || targetNode == null)
        {
            Debug.LogWarning("Start or Target node was null.");
            return null;
        }

        if (startNode == null || targetNode == null || !startNode.walkable) return null;

        if (!targetNode.walkable)
        {
            Node alt = FindClosestWalkableNode(targetNode);
            if (alt == null) return null;
            targetNode = alt;
        }

        BinaryHeap<Node> openSet = new(gridSizeX * gridSizeY);
        HashSet<Node> closedSet = new();
        openSet.Add(startNode);

        while (openSet.Count > 0)
        {
            Node current = openSet.RemoveFirst();
            closedSet.Add(current);

            if (current == targetNode)
            {
                var path = RetracePath(startNode, targetNode);
                pathCache[(startPos, targetPos)] = path;
                return path;
            }

            foreach (Node neighbor in GetNeighbors(current))
            {
                if (!neighbor.walkable || closedSet.Contains(neighbor)) continue;

                int newCost = current.gCost + GetDistance(current, neighbor);
                if (newCost < neighbor.gCost || !openSet.Contains(neighbor))
                {
                    neighbor.gCost = newCost;
                    neighbor.hCost = GetDistance(neighbor, targetNode);
                    neighbor.parent = current;

                    if (!openSet.Contains(neighbor)) openSet.Add(neighbor);
                    else openSet.UpdateItem(neighbor);
                }
            }
        }

        return null;
    }

    Node FindClosestWalkableNode(Node node)
    {
        Queue<Node> queue = new();
        HashSet<Node> visited = new();
        queue.Enqueue(node);
        visited.Add(node);

        while (queue.Count > 0)
        {
            Node current = queue.Dequeue();
            if (current.walkable) return current;

            foreach (Node neighbor in GetNeighbors(current))
            {
                if (!visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }
        }
        return null;
    }

    List<Node> GetNeighbors(Node node)
    {
        List<Node> neighbors = new();
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0) continue;
                int checkX = node.gridX + x;
                int checkY = node.gridY + y;
                if (checkX >= 0 && checkX < gridSizeX && checkY >= 0 && checkY < gridSizeY)
                {
                    neighbors.Add(grid[checkX, checkY]);
                }
            }
        }
        return neighbors;
    }

    List<Vector3> RetracePath(Node startNode, Node endNode)
    {
        List<Vector3> path = new();
        Node current = endNode;
        while (current != startNode)
        {
            path.Add(current.worldPosition);
            current = current.parent;
        }
        path.Reverse();
        return path;
    }

    int GetDistance(Node a, Node b)
    {
        int dx = Mathf.Abs(a.gridX - b.gridX);
        int dy = Mathf.Abs(a.gridY - b.gridY);
        return (dx > dy) ? 14 * dy + 10 * (dx - dy) : 14 * dx + 10 * (dy - dx);
    }
}

// --- Binary Heap Class ---
public class BinaryHeap<T> where T : IHeapItem<T>
{
    T[] items;
    int count;

    public BinaryHeap(int maxSize)
    {
        items = new T[maxSize];
    }

    public void Add(T item)
    {
        item.HeapIndex = count;
        items[count] = item;
        SortUp(item);
        count++;
    }

    public T RemoveFirst()
    {
        T first = items[0];
        count--;
        items[0] = items[count];
        items[0].HeapIndex = 0;
        SortDown(items[0]);
        return first;
    }

    public void UpdateItem(T item) => SortUp(item);
    public int Count => count;
    public bool Contains(T item) => Equals(items[item.HeapIndex], item);

    void SortDown(T item)
    {
        while (true)
        {
            int left = item.HeapIndex * 2 + 1;
            int right = item.HeapIndex * 2 + 2;
            int swap = 0;

            if (left < count)
            {
                swap = left;
                if (right < count && items[right].CompareTo(items[left]) < 0)
                    swap = right;

                if (item.CompareTo(items[swap]) > 0)
                    Swap(item, items[swap]);
                else return;
            }
            else return;
        }
    }

    void SortUp(T item)
    {
        int parent = (item.HeapIndex - 1) / 2;
        while (item.HeapIndex > 0 && item.CompareTo(items[parent]) < 0)
        {
            Swap(item, items[parent]);
            parent = (item.HeapIndex - 1) / 2;
        }
    }

    void Swap(T a, T b)
    {
        items[a.HeapIndex] = b;
        items[b.HeapIndex] = a;
        int temp = a.HeapIndex;
        a.HeapIndex = b.HeapIndex;
        b.HeapIndex = temp;
    }
}

public interface IHeapItem<T> : System.IComparable<T>
{
    int HeapIndex { get; set; }
}

// Update your Node class:
public class Node : IHeapItem<Node>
{
    public bool walkable;
    public Vector3 worldPosition;
    public int gridX, gridY;
    public int gCost, hCost;
    public Node parent;

    public int FCost => gCost + hCost;
    public int HeapIndex { get; set; }

    public Node(bool walkable, Vector3 worldPosition, int gridX, int gridY)
    {
        this.walkable = walkable;
        this.worldPosition = worldPosition;
        this.gridX = gridX;
        this.gridY = gridY;
    }

    public int CompareTo(Node other)
    {
        int compare = FCost.CompareTo(other.FCost);
        if (compare == 0) compare = hCost.CompareTo(other.hCost);
        return -compare;
    }
}




// The Node class is unchanged and does not need to be modified.
// public class Node { ... }


// using System.Collections.Generic;
// using UnityEngine;

// public class AStarGridManager : MonoBehaviour
// {
//     public LayerMask unwalkableMask;
//     public Vector2 gridWorldSize;
//     public float nodeRadius = 0.5f;

//     private float nodeDiameter;
//     private int gridSizeX, gridSizeY;
//     private Node[,] grid;

//     void Awake()
//     {
//         nodeDiameter = nodeRadius * 2;
//         gridSizeX = Mathf.RoundToInt(gridWorldSize.x / nodeDiameter);
//         gridSizeY = Mathf.RoundToInt(gridWorldSize.y / nodeDiameter);
//         CreateGrid();
//     }

//     void CreateGrid()
//     {
//         grid = new Node[gridSizeX, gridSizeY];
//         Vector3 worldBottomLeft = transform.position - Vector3.right * gridWorldSize.x / 2
//                                                   - Vector3.up * gridWorldSize.y / 2;

//         for (int x = 0; x < gridSizeX; x++)
//         {
//             for (int y = 0; y < gridSizeY; y++)
//             {
//                 Vector3 worldPoint = worldBottomLeft + Vector3.right * (x * nodeDiameter + nodeRadius)
//                                                     + Vector3.up * (y * nodeDiameter + nodeRadius);
//                 bool walkable = !Physics2D.OverlapCircle(worldPoint, nodeRadius, unwalkableMask);
//                 grid[x, y] = new Node(walkable, worldPoint, x, y);
//             }
//         }
//     }

//     public List<Vector3> FindPath(Vector3 startPos, Vector3 targetPos)
//     {
//         Node startNode = NodeFromWorldPoint(startPos);
//         Node targetNode = NodeFromWorldPoint(targetPos);

//         if (!startNode.walkable || !targetNode.walkable) return null;

//         List<Node> openSet = new List<Node> { startNode };
//         HashSet<Node> closedSet = new HashSet<Node>();

//         while (openSet.Count > 0)
//         {
//             Node current = openSet[0];
//             for (int i = 1; i < openSet.Count; i++)
//             {
//                 if (openSet[i].FCost < current.FCost || openSet[i].FCost == current.FCost && openSet[i].hCost < current.hCost)
//                 {
//                     current = openSet[i];
//                 }
//             }

//             openSet.Remove(current);
//             closedSet.Add(current);

//             if (current == targetNode)
//                 return RetracePath(startNode, targetNode);

//             foreach (Node neighbor in GetNeighbors(current))
//             {
//                 if (!neighbor.walkable || closedSet.Contains(neighbor)) continue;

//                 int newCost = current.gCost + GetDistance(current, neighbor);
//                 if (newCost < neighbor.gCost || !openSet.Contains(neighbor))
//                 {
//                     neighbor.gCost = newCost;
//                     neighbor.hCost = GetDistance(neighbor, targetNode);
//                     neighbor.parent = current;

//                     if (!openSet.Contains(neighbor)) openSet.Add(neighbor);
//                 }
//             }
//         }

//         return null;
//     }

//     List<Vector3> RetracePath(Node startNode, Node endNode)
//     {
//         List<Vector3> path = new List<Vector3>();
//         Node current = endNode;

//         while (current != startNode)
//         {
//             path.Add(current.worldPosition);
//             current = current.parent;
//         }

//         path.Reverse();
//         return path;
//     }

//     Node NodeFromWorldPoint(Vector3 worldPosition)
//     {
//         float percentX = Mathf.Clamp01((worldPosition.x + gridWorldSize.x / 2) / gridWorldSize.x);
//         float percentY = Mathf.Clamp01((worldPosition.y + gridWorldSize.y / 2) / gridWorldSize.y);
//         int x = Mathf.RoundToInt((gridSizeX - 1) * percentX);
//         int y = Mathf.RoundToInt((gridSizeY - 1) * percentY);
//         return grid[x, y];
//     }

//     List<Node> GetNeighbors(Node node)
//     {
//         List<Node> neighbors = new List<Node>();
//         for (int x = -1; x <= 1; x++)
//         {
//             for (int y = -1; y <= 1; y++)
//             {
//                 if (x == 0 && y == 0) continue;

//                 int checkX = node.gridX + x;
//                 int checkY = node.gridY + y;

//                 if (checkX >= 0 && checkX < gridSizeX && checkY >= 0 && checkY < gridSizeY)
//                 {
//                     neighbors.Add(grid[checkX, checkY]);
//                 }
//             }
//         }

//         return neighbors;
//     }

//     int GetDistance(Node a, Node b)
//     {
//         int dx = Mathf.Abs(a.gridX - b.gridX);
//         int dy = Mathf.Abs(a.gridY - b.gridY);
//         return (dx > dy) ? 14 * dy + 10 * (dx - dy) : 14 * dx + 10 * (dy - dx);
//     }

//     public class Node
//     {
//         public bool walkable;
//         public Vector3 worldPosition;
//         public int gridX, gridY;
//         public int gCost, hCost;
//         public Node parent;

//         public int FCost => gCost + hCost;

//         public Node(bool walkable, Vector3 pos, int x, int y)
//         {
//             this.walkable = walkable;
//             this.worldPosition = pos;
//             this.gridX = x;
//             this.gridY = y;
//         }
//     }
//     void OnDrawGizmos()
//     {
//         Gizmos.color = Color.green;
//         Gizmos.DrawWireCube(transform.position, new Vector3(gridWorldSize.x, gridWorldSize.y, 1));

//         if (grid != null)
//         {
//             foreach (var node in grid)
//             {
//                 Gizmos.color = node.walkable ? Color.white : Color.red;
//                 Gizmos.DrawCube(node.worldPosition, Vector3.one * (nodeRadius * 1.5f));
//             }
//         }
//     }


// }
