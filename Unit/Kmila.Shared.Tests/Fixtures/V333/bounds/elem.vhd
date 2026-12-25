entity elem is end entity;
architecture a of elem is
  type arr is array (0 to 3) of integer range 0 to 9;
  signal s : arr := (others => 0);
begin
  process begin
    wait for 1 ns;
    s(1) <= 12;
    wait for 1 ns;
    report "after";
    wait;
  end process;
end architecture;
