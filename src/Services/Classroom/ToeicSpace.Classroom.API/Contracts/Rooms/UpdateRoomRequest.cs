namespace ToeicSpace.Classroom.API.Contracts.Rooms;

public sealed record UpdateRoomRequest(Guid CenterId, string Name, int Capacity);
