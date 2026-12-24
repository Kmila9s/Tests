entity realr is end entity;
architecture a of realr is
  subtype prob is real range 0.0 to 1.0;
  signal p : prob := 0.0;
begin
  process begin
    wait for 1 ns;
    p <= 1.5;
    wait for 1 ns;
    report "after";
    wait;
  end process;
end architecture;
